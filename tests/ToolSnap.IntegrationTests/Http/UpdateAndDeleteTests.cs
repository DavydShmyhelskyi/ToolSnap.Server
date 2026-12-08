using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class UpdateAndDeleteTests(ApiFactory factory)
{
    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private sealed record VehicleWithoutPrice(string PlateNumber);

    [Fact]
    public async Task Vehicle_price_survives_an_update_without_price()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var category = await CreatedIdAsync(client, "vehicle-categories",
            new CreateVehicleCategoryDto($"cat-{Guid.NewGuid():N}"));
        var status = (await (await client.GetAsync("vehicle-statuses")).ReadAsync<List<JsonElement>>())
            .First().GetProperty("id").GetGuid();
        var vehicle = await CreatedIdAsync(client, "vehicles",
            new CreateVehicleDto(category, status, null, null, "AA0001BB", null, 2020, 250000m));

        var updated = await (await client.PutAsJsonAsync($"vehicles/{vehicle}", new VehicleWithoutPrice("AA0002BB")))
            .ReadAsync<JsonElement>();

        Assert.Equal(250000m, updated.GetProperty("price").GetDecimal());
    }

    [Fact]
    public async Task Tool_update_saves_a_new_type()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var oldType = await IdOfAsync(client, "tool-types", "дриль");
        var newType = await CreatedIdAsync(client, "tool-types", new CreateToolTypeDto($"type-{Guid.NewGuid():N}"));
        var status = await IdOfAsync(client, "tool-statuses", "доступний");
        var tool = await CreatedIdAsync(client, "tools", new CreateToolDto(oldType, null, null, status, null, 10m));

        var response = await client.PutAsJsonAsync($"tools/{tool}", new UpdateToolDto(newType, null, null, null));
        var stored = await (await client.GetAsync($"tools/{tool}")).ReadAsync<ToolDto>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(newType, stored.ToolTypeId);
    }

    [Fact]
    public async Task Deleting_a_used_dictionary_entry_is_a_conflict_not_a_failure()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var type = await CreatedIdAsync(client, "tool-types", new CreateToolTypeDto($"type-{Guid.NewGuid():N}"));
        var brand = await CreatedIdAsync(client, "brands", new CreateBrandDto($"brand-{Guid.NewGuid():N}"));
        var model = await CreatedIdAsync(client, "models",
            new CreateModelDto($"model-{Guid.NewGuid():N}", brand, type));
        var status = await IdOfAsync(client, "tool-statuses", "доступний");
        await CreatedIdAsync(client, "tools", new CreateToolDto(type, brand, model, status, null, 10m));
        var locationType = await CreatedIdAsync(client, "location-types",
            new CreateLocationTypeDto($"lt-{Guid.NewGuid():N}"));
        await CreatedIdAsync(client, "locations",
            new CreateLocationDto($"loc-{Guid.NewGuid():N}", locationType, null, 50, 30));

        foreach (var route in new[]
                 {
                     $"tool-types/{type}", $"brands/{brand}", $"models/{model}", $"location-types/{locationType}"
                 })
        {
            var response = await client.DeleteAsync(route);
            var reason = await response.Content.ReadAsStringAsync();

            Assert.True(response.StatusCode == HttpStatusCode.Conflict, $"{route}: {response.StatusCode} {reason}");
            Assert.Contains("використовується", reason);
        }
    }
}
