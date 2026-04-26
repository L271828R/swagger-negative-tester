import argparse
import sqlite3
from flask import Flask, request, jsonify
from flasgger import Swagger

app = Flask(__name__)

swagger_config = {
    "headers": [],
    "specs": [
        {
            "endpoint": "apispec",
            "route": "/apispec.json",
            "rule_filter": lambda rule: True,
            "model_filter": lambda tag: True,
        }
    ],
    "static_url_path": "/flasgger_static",
    "swagger_ui": True,
    "specs_route": "/docs",
}

swagger_template = {
    "info": {
        "title": "Fruit Favorites API",
        "description": "API to manage users' favorite fruits",
        "version": "1.0.0",
    },
    "consumes": ["application/json"],
    "produces": ["application/json"],
}

Swagger(app, config=swagger_config, template=swagger_template)

DATABASE = "fruits.db"


def get_db():
    conn = sqlite3.connect(DATABASE)
    conn.row_factory = sqlite3.Row
    return conn


def init_db():
    conn = get_db()
    conn.execute(
        """
        CREATE TABLE IF NOT EXISTS favorites (
            id    INTEGER PRIMARY KEY AUTOINCREMENT,
            user  TEXT    NOT NULL UNIQUE,
            fruit TEXT    NOT NULL
        )
        """
    )
    conn.commit()
    conn.close()


@app.route("/fruits/favorite/<string:user>", methods=["GET"])
def get_favorite_fruit(user):
    """
    Get a user's favorite fruit.
    ---
    tags:
      - Fruits
    parameters:
      - name: user
        in: path
        type: string
        required: true
        minLength: 1
        maxLength: 50
        description: The username whose favorite fruit to retrieve.
    responses:
      200:
        description: Favorite fruit found.
        schema:
          properties:
            user:
              type: string
            fruit:
              type: string
      404:
        description: No favorite fruit recorded for this user.
        schema:
          properties:
            error:
              type: string
    """
    conn = get_db()
    row = conn.execute(
        "SELECT user, fruit FROM favorites WHERE user = ?", (user,)
    ).fetchone()
    conn.close()

    if row is None:
        return jsonify({"error": f"No favorite fruit found for user '{user}'"}), 404

    return jsonify({"user": row["user"], "fruit": row["fruit"]}), 200


@app.route("/fruits/favorite", methods=["POST"])
def set_favorite_fruit():
    """
    Set or update a user's favorite fruit.
    ---
    tags:
      - Fruits
    parameters:
      - in: body
        name: body
        required: true
        schema:
          required:
            - user
            - fruit
          properties:
            user:
              type: string
              description: The username.
              minLength: 1
              maxLength: 50
            fruit:
              type: string
              description: The favorite fruit.
              enum:
                - apple
                - banana
                - cherry
                - grape
                - mango
                - orange
                - strawberry
    responses:
      201:
        description: Favorite fruit saved.
        schema:
          properties:
            message:
              type: string
            user:
              type: string
            fruit:
              type: string
      400:
        description: Invalid or missing input.
        schema:
          properties:
            error:
              type: string
    """
    data = request.get_json(silent=True)
    if not data:
        return jsonify({"error": "Request body must be valid JSON"}), 400

    user = data.get("user", "").strip()
    fruit = data.get("fruit", "").strip()

    if not user:
        return jsonify({"error": "'user' field is required and cannot be empty"}), 400
    if not fruit:
        return jsonify({"error": "'fruit' field is required and cannot be empty"}), 400

    valid_fruits = ["apple", "banana", "cherry", "grape", "mango", "orange", "strawberry"]
    if fruit not in valid_fruits:
        return jsonify({"error": f"Invalid fruit. Allowed values: {', '.join(valid_fruits)}"}), 400

    conn = get_db()
    conn.execute(
        """
        INSERT INTO favorites (user, fruit) VALUES (?, ?)
        ON CONFLICT(user) DO UPDATE SET fruit = excluded.fruit
        """,
        (user, fruit),
    )
    conn.commit()
    conn.close()

    return jsonify({"message": "Favorite fruit saved", "user": user, "fruit": fruit}), 201


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Fruit Favorites API")
    parser.add_argument("--port", type=int, default=5000, help="Port to run on (default: 5000)")
    args = parser.parse_args()

    init_db()
    app.run(debug=True, port=args.port)
