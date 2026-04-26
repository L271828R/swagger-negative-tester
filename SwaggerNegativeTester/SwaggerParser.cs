using Microsoft.OpenApi.Models;
using Microsoft.OpenApi.Readers;

namespace SwaggerNegativeTester;

public static class SwaggerParser
{
    public static OpenApiDocument? Parse(string source)
    {
        Stream stream = IsUrl(source)
            ? FetchUrl(source)
            : File.OpenRead(source);

        using (stream)
        {
            var reader   = new OpenApiStreamReader();
            var document = reader.Read(stream, out var diagnostic);

            if (diagnostic.Errors.Count > 0)
            {
                Console.Error.WriteLine("OpenAPI parse warnings / errors:");
                foreach (var error in diagnostic.Errors)
                    Console.Error.WriteLine($"  - {error.Message}");
            }

            return document;
        }
    }

    private static bool IsUrl(string source) =>
        source.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
        source.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    private static Stream FetchUrl(string url)
    {
        using var client = new HttpClient();
        var bytes = client.GetByteArrayAsync(url).GetAwaiter().GetResult();
        return new MemoryStream(bytes);
    }
}
