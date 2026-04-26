# Swagger Negative Test Suggester

A two-part project for QA engineers: a sample **Flask API** to generate a Swagger spec, and a **C# console tool** that reads any Swagger / OpenAPI JSON and produces a Markdown report of negative test suggestions per endpoint.

---

## Project Structure

```
.
├── flask-fruit-api/          # Sample REST API (Python + Flask + SQLite3)
│   ├── app.py
│   └── requirements.txt
└── SwaggerNegativeTester/    # Negative test generator (C# .NET console app)
    ├── SwaggerNegativeTester.csproj
    ├── Program.cs
    ├── SwaggerParser.cs
    ├── NegativeTestGenerator.cs
    └── MarkdownReporter.cs
```

---

## Part 1 — Flask Fruit API

A minimal REST API for managing users' favourite fruits, used as a demo Swagger source.

### Endpoints

| Method | Path | Description |
|--------|------|-------------|
| `GET` | `/fruits/favorite/{user}` | Get a user's favourite fruit |
| `POST` | `/fruits/favorite` | Set or update a user's favourite fruit |
| `GET` | `/docs` | Swagger UI |
| `GET` | `/apispec.json` | Raw OpenAPI JSON spec |

### Setup

```bash
cd flask-fruit-api
python3 -m venv venv
source venv/bin/activate
pip install -r requirements.txt
```

### Run

```bash
python app.py                 # default port 5000
python app.py --port 3000     # custom port
```

### Example requests

```bash
# Set a favourite fruit
curl -X POST http://127.0.0.1:3000/fruits/favorite \
  -H "Content-Type: application/json" \
  -d '{"user": "alice", "fruit": "mango"}'

# Get a favourite fruit
curl http://127.0.0.1:3000/fruits/favorite/alice
```

---

## Part 2 — SwaggerNegativeTester

A C# console app that reads a Swagger / OpenAPI JSON (from a file or a live URL) and outputs a Markdown report with negative test suggestions grouped by category.

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)

### Build

```bash
cd SwaggerNegativeTester
dotnet build
```

### Run

```bash
# From a live URL (Flask app must be running)
dotnet run -- http://127.0.0.1:3000/apispec.json

# From a local file
dotnet run -- ./swagger.json

# Write report to a file
dotnet run -- http://127.0.0.1:3000/apispec.json report.md
```

### Test categories generated

| Category | Description |
|----------|-------------|
| Missing Required | Omit each required parameter or field |
| Type Violation | Send wrong data type |
| Null Value | Send `null` for each field |
| Empty / Whitespace | Send empty or whitespace-only strings |
| Invalid Enum | Send a value outside the allowed enum |
| Length Boundary | Exceed `minLength` / `maxLength` |
| Numeric Boundary | Go below `minimum` or above `maximum` |
| Format Violation | Break `email`, `uuid`, `date`, `date-time` formats |
| Pattern Violation | Send a string that fails a regex `pattern` |
| Missing Body | Send request with no body |
| Malformed JSON | Send invalid JSON as body |
| Wrong Content-Type | Send body as `text/plain` |
| Authentication | Missing or invalid auth token |
| Wrong Method | Use wrong HTTP verb on the endpoint |

### Sample output

```markdown
## POST /fruits/favorite

### Missing Required Field
| # | Test Description | Expected Response |
|---|-----------------|-------------------|
| 1 | Send a body that omits the required field `user`. | `400 Bad Request` |
| 2 | Send a body that omits the required field `fruit`. | `400 Bad Request` |

### Invalid Enum
| # | Test Description | Expected Response |
|---|-----------------|-------------------|
| 1 | Send `"INVALID_VALUE"` for enum field `fruit` (allowed: "apple", "banana", ...). | `400 Bad Request` |
```

---

## End-to-end workflow

```bash
# 1. Start the Flask API
cd flask-fruit-api && source venv/bin/activate && python app.py --port 3000

# 2. In a second terminal, run the tester
cd SwaggerNegativeTester
dotnet run -- http://127.0.0.1:3000/apispec.json report.md

# 3. Open the report
open report.md
```
