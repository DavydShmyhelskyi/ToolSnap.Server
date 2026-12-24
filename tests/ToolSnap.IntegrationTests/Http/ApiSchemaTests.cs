using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.Swagger;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Опис API для клієнтів — <c>docs/openapi.json</c>. З ним панель і застосунок звіряють свої підроблені
/// відповіді, тож файл має збігатися з кодом. Оновити: <c>UPDATE_OPENAPI=1 dotnet test --filter ApiSchemaTests</c>.
/// </summary>
[Collection(ApiCollection.Name)]
public class ApiSchemaTests(ApiFactory factory)
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [Fact]
    public async Task The_schema_file_matches_the_api()
    {
        var document = factory.Services.GetRequiredService<ISwaggerProvider>().GetSwagger("v1");
        var actual = Sorted(JsonNode.Parse(await document.SerializeAsJsonAsync(OpenApiSpecVersion.OpenApi3_0))!)
            .ToJsonString(Readable).ReplaceLineEndings("\n") + "\n";

        var file = Path.Combine(Root(), "docs", "openapi.json");
        if (Environment.GetEnvironmentVariable("UPDATE_OPENAPI") == "1")
            await File.WriteAllTextAsync(file, actual);

        var saved = File.Exists(file) ? (await File.ReadAllTextAsync(file)).ReplaceLineEndings("\n") : "";
        Assert.True(actual == saved,
            "docs/openapi.json не відповідає API. Оновіть: UPDATE_OPENAPI=1 dotnet test --filter ApiSchemaTests");
    }

    /// <summary>Порядок полів не має залежати від порядку реєстрації, інакше файл змінюється без причини.</summary>
    private static JsonNode Sorted(JsonNode node) => node switch
    {
        JsonObject o => new JsonObject(o.OrderBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => KeyValuePair.Create(p.Key, p.Value is null ? null : Sorted(p.Value)))),
        JsonArray a => new JsonArray(a.Select(v => v is null ? null : Sorted(v)).ToArray()),
        _ => node.DeepClone()
    };

    private static string Root()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "Api")))
            folder = folder.Parent;
        return folder!.FullName;
    }
}
