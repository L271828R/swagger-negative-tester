using SwaggerNegativeTester;

if (args.Length == 0)
{
    Console.WriteLine("Usage: SwaggerNegativeTester <swagger-source> [output.md]");
    Console.WriteLine("  swagger-source  URL or file path to a Swagger / OpenAPI JSON");
    Console.WriteLine("  output.md       Optional output file (defaults to stdout)");
    Console.WriteLine();
    Console.WriteLine("Examples:");
    Console.WriteLine("  dotnet run -- http://127.0.0.1:3000/apispec.json");
    Console.WriteLine("  dotnet run -- ./swagger.json report.md");
    return 1;
}

string swaggerPath = args[0];
bool isUrl = swaggerPath.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
             swaggerPath.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

if (!isUrl && !File.Exists(swaggerPath))
{
    Console.Error.WriteLine($"Error: file not found — {swaggerPath}");
    return 1;
}

Console.Error.WriteLine($"Parsing {swaggerPath} ...");

var document = SwaggerParser.Parse(swaggerPath);
if (document is null)
{
    Console.Error.WriteLine("Error: could not parse the OpenAPI document.");
    return 1;
}

var generator  = new NegativeTestGenerator();
var endpointResults = generator.Analyze(document);

string markdown = MarkdownReporter.Render(document.Info?.Title ?? "API", endpointResults);

if (args.Length >= 2)
{
    File.WriteAllText(args[1], markdown);
    Console.Error.WriteLine($"Report written to {args[1]}");
}
else
{
    Console.WriteLine(markdown);
}

return 0;
