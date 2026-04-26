using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;

namespace SwaggerNegativeTester;

public record TestSuggestion(string Category, string Description, string ExpectedStatus);

public record EndpointResult(
    string Method,
    string Path,
    string? Summary,
    List<TestSuggestion> Suggestions
);

public class NegativeTestGenerator
{
    public List<EndpointResult> Analyze(OpenApiDocument document)
    {
        var results = new List<EndpointResult>();

        foreach (var (path, pathItem) in document.Paths)
        {
            foreach (var (operationType, operation) in pathItem.Operations)
            {
                var suggestions = new List<TestSuggestion>();

                // ── Parameters (path, query, header) ────────────────────────
                foreach (var param in operation.Parameters)
                    suggestions.AddRange(SuggestionsForParameter(param));

                // ── Request body ─────────────────────────────────────────────
                if (operation.RequestBody is not null)
                    suggestions.AddRange(SuggestionsForRequestBody(operation.RequestBody));

                // ── Security ─────────────────────────────────────────────────
                bool hasSecurity = (operation.Security is { Count: > 0 })
                                || (document.SecurityRequirements is { Count: > 0 });
                if (hasSecurity)
                {
                    suggestions.Add(new TestSuggestion(
                        "Authentication",
                        "Send request with no `Authorization` header / token.",
                        "401 Unauthorized"));

                    suggestions.Add(new TestSuggestion(
                        "Authentication",
                        "Send request with an expired or invalid token.",
                        "401 Unauthorized"));
                }

                // ── Wrong HTTP method ─────────────────────────────────────────
                suggestions.Add(new TestSuggestion(
                    "Wrong Method",
                    $"Send a `{WrongMethod(operationType)}` request to `{path}` instead of `{operationType.ToString().ToUpper()}`.",
                    "405 Method Not Allowed"));

                results.Add(new EndpointResult(
                    operationType.ToString().ToUpper(),
                    path,
                    operation.Summary,
                    suggestions));
            }
        }

        return results;
    }

    // ── Parameter analysis ────────────────────────────────────────────────────

    private static IEnumerable<TestSuggestion> SuggestionsForParameter(OpenApiParameter param)
    {
        var suggestions = new List<TestSuggestion>();
        string label    = $"`{param.Name}` ({param.In})";
        var schema      = param.Schema;

        if (param.Required)
        {
            suggestions.Add(new TestSuggestion(
                "Missing Required",
                $"Omit the required parameter {label}.",
                "400 Bad Request"));
        }

        if (schema is null) return suggestions;

        suggestions.AddRange(SchemaViolations(label, schema));
        return suggestions;
    }

    // ── Request body analysis ─────────────────────────────────────────────────

    private static IEnumerable<TestSuggestion> SuggestionsForRequestBody(OpenApiRequestBody body)
    {
        var suggestions = new List<TestSuggestion>();

        suggestions.Add(new TestSuggestion(
            "Missing Body",
            "Send the request with no body at all.",
            "400 Bad Request"));

        suggestions.Add(new TestSuggestion(
            "Wrong Content-Type",
            "Send the body with `Content-Type: text/plain` instead of `application/json`.",
            "400 Bad Request or 415 Unsupported Media Type"));

        suggestions.Add(new TestSuggestion(
            "Malformed JSON",
            "Send a body that is not valid JSON (e.g., `{user: missing_quotes}`).",
            "400 Bad Request"));

        // Dig into the JSON schema if available
        if (body.Content.TryGetValue("application/json", out var mediaType) && mediaType.Schema is not null)
        {
            var schema = mediaType.Schema;

            // Required fields
            foreach (var required in schema.Required ?? new HashSet<string>())
            {
                suggestions.Add(new TestSuggestion(
                    "Missing Required Field",
                    $"Send a body that omits the required field `{required}`.",
                    "400 Bad Request"));
            }

            // Per-property violations
            foreach (var (propName, propSchema) in schema.Properties ?? new Dictionary<string, OpenApiSchema>())
            {
                string label = $"`{propName}` (body)";
                suggestions.AddRange(SchemaViolations(label, propSchema));
            }

            // Extra unknown field (if additionalProperties is false)
            if (schema.AdditionalPropertiesAllowed == false)
            {
                suggestions.Add(new TestSuggestion(
                    "Extra Fields",
                    "Send a body containing an unknown/extra field (e.g., `\"unknownField\": \"value\"`).",
                    "400 Bad Request"));
            }
        }

        return suggestions;
    }

    // ── Schema-level rule engine ──────────────────────────────────────────────

    private static IEnumerable<TestSuggestion> SchemaViolations(string label, OpenApiSchema schema)
    {
        var s = new List<TestSuggestion>();

        // Null
        s.Add(new TestSuggestion(
            "Null Value",
            $"Send `null` for {label}.",
            "400 Bad Request"));

        switch (schema.Type)
        {
            case "string":
                s.Add(new TestSuggestion(
                    "Type Violation",
                    $"Send an integer (e.g., `12345`) for string field {label}.",
                    "400 Bad Request"));

                s.Add(new TestSuggestion(
                    "Empty Value",
                    $"Send an empty string (`\"\"`) for {label}.",
                    "400 Bad Request"));

                s.Add(new TestSuggestion(
                    "Whitespace Only",
                    $"Send a whitespace-only string (`\"   \"`) for {label}.",
                    "400 Bad Request"));

                if (schema.MaxLength is null)
                {
                    s.Add(new TestSuggestion(
                        "Oversized Input",
                        $"Send a very long string (e.g., 10 000 characters) for {label} to probe for length limits.",
                        "400 Bad Request or 413 Payload Too Large"));
                }
                break;

            case "integer":
            case "number":
                s.Add(new TestSuggestion(
                    "Type Violation",
                    $"Send a non-numeric string (e.g., `\"abc\"`) for numeric field {label}.",
                    "400 Bad Request"));

                if (schema.Type == "integer")
                {
                    s.Add(new TestSuggestion(
                        "Type Violation",
                        $"Send a floating-point value (e.g., `1.5`) for integer field {label}.",
                        "400 Bad Request"));
                }
                break;

            case "boolean":
                s.Add(new TestSuggestion(
                    "Type Violation",
                    $"Send `\"yes\"` or integer `1` instead of a boolean for {label}.",
                    "400 Bad Request"));
                break;

            case "array":
                s.Add(new TestSuggestion(
                    "Type Violation",
                    $"Send a plain string instead of an array for {label}.",
                    "400 Bad Request"));

                s.Add(new TestSuggestion(
                    "Empty Array",
                    $"Send an empty array (`[]`) for {label}.",
                    "400 Bad Request (if items are required)"));
                break;
        }

        // Format violations
        switch (schema.Format)
        {
            case "email":
                s.Add(new TestSuggestion(
                    "Format Violation",
                    $"Send `\"not-an-email\"` for email-formatted field {label}.",
                    "400 Bad Request"));
                break;
            case "uuid":
                s.Add(new TestSuggestion(
                    "Format Violation",
                    $"Send `\"not-a-uuid\"` for UUID-formatted field {label}.",
                    "400 Bad Request"));
                break;
            case "date":
                s.Add(new TestSuggestion(
                    "Format Violation",
                    $"Send `\"2024-13-45\"` (invalid date) for date field {label}.",
                    "400 Bad Request"));
                break;
            case "date-time":
                s.Add(new TestSuggestion(
                    "Format Violation",
                    $"Send `\"not-a-datetime\"` for date-time field {label}.",
                    "400 Bad Request"));
                break;
            case "int32":
            case "int64":
                s.Add(new TestSuggestion(
                    "Overflow",
                    $"Send `99999999999999999` (overflow value) for {label}.",
                    "400 Bad Request"));
                break;
        }

        // Enum violations
        if (schema.Enum is { Count: > 0 })
        {
            s.Add(new TestSuggestion(
                "Invalid Enum",
                $"Send `\"INVALID_VALUE\"` for enum field {label} (allowed: {string.Join(", ", schema.Enum.Select(EnumValueToString))}).",
                "400 Bad Request"));

            s.Add(new TestSuggestion(
                "Invalid Enum",
                $"Send a valid enum value with wrong casing (e.g., `\"APPLE\"` vs `\"apple\"`) for {label}.",
                "400 Bad Request (if case-sensitive)"));
        }

        // MinLength / MaxLength
        if (schema.MinLength is > 0)
        {
            int tooShortLen = schema.MinLength.Value - 1;
            string tooShort = tooShortLen == 0 ? "empty string" : $"a string of {tooShortLen} char(s)";
            s.Add(new TestSuggestion(
                "Length Boundary",
                $"Send {tooShort} for {label} (minLength = {schema.MinLength}).",
                "400 Bad Request"));
        }

        if (schema.MaxLength is not null)
        {
            s.Add(new TestSuggestion(
                "Length Boundary",
                $"Send a string of {schema.MaxLength.Value + 1} characters for {label} (maxLength = {schema.MaxLength}).",
                "400 Bad Request"));
        }

        // Minimum / Maximum
        if (schema.Minimum is not null)
        {
            s.Add(new TestSuggestion(
                "Numeric Boundary",
                $"Send `{schema.Minimum.Value - 1}` for {label} (minimum = {schema.Minimum}).",
                "400 Bad Request"));
        }

        if (schema.Maximum is not null)
        {
            s.Add(new TestSuggestion(
                "Numeric Boundary",
                $"Send `{schema.Maximum.Value + 1}` for {label} (maximum = {schema.Maximum}).",
                "400 Bad Request"));
        }

        // Pattern
        if (!string.IsNullOrEmpty(schema.Pattern))
        {
            s.Add(new TestSuggestion(
                "Pattern Violation",
                $"Send a string that does **not** match the pattern `{schema.Pattern}` for {label}.",
                "400 Bad Request"));
        }

        return s;
    }

    private static string EnumValueToString(IOpenApiAny value) => value switch
    {
        OpenApiString s  => $"\"{s.Value}\"",
        OpenApiInteger i => i.Value.ToString(),
        OpenApiLong l    => l.Value.ToString(),
        OpenApiDouble d  => d.Value.ToString(),
        OpenApiFloat f   => f.Value.ToString(),
        OpenApiBoolean b => b.Value.ToString().ToLower(),
        _                => value.AnyType.ToString(),
    };

    private static string WrongMethod(OperationType current) => current switch
    {
        OperationType.Get    => "POST",
        OperationType.Post   => "GET",
        OperationType.Put    => "GET",
        OperationType.Patch  => "GET",
        OperationType.Delete => "POST",
        _                    => "GET",
    };
}
