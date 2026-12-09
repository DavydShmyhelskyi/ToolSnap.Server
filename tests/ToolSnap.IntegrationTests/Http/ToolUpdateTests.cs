using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Редагування інструмента: усі поля форми, зокрема статус, зберігаються.</summary>
[Collection(ApiCollection.Name)]
public class ToolUpdateTests(ApiFactory factory)
{
    private sealed record Titled(Guid Id, string Title);

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    [Fact]
    public async Task Put_saves_status_serial_price_and_type_and_keeps_omitted_fields()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var available = await IdOfAsync(client, "tool-statuses", "доступний");
        var other = (await (await client.GetAsync("tool-statuses")).ReadAsync<List<Titled>>())
            .First(s => s.Id != available);
        var drill = await IdOfAsync(client, "tool-types", "дриль");
        var tool = await (await client.PostAsJsonAsync("tools", new CreateToolDto(
            drill, null, null, available, $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ReadAsync<ToolDto>();

        var changed = await (await client.PutAsJsonAsync($"tools/{tool.Id}",
            new UpdateToolDto(drill, null, null, "NEW-SERIAL", 2000m, other.Id))).ReadAsync<ToolDto>();
        var reread = await (await client.GetAsync($"tools/{tool.Id}")).ReadAsync<ToolDto>();

        Assert.Equal(other.Id, changed.ToolStatusId);
        Assert.Equal(other.Id, reread.ToolStatusId);
        Assert.Equal("NEW-SERIAL", reread.SerialNumber);
        Assert.Equal(2000m, reread.Price);

        // Без статуса в тілі статус не чіпається.
        var kept = await (await client.PutAsJsonAsync($"tools/{tool.Id}",
            new UpdateToolDto(drill, null, null, "NEW-SERIAL", 2100m))).ReadAsync<ToolDto>();
        Assert.Equal(other.Id, kept.ToolStatusId);
        Assert.Equal(2100m, kept.Price);
    }

    [Fact]
    public async Task Put_rejects_a_status_that_is_not_in_the_companys_dictionary()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var drill = await IdOfAsync(client, "tool-types", "дриль");
        var tool = await (await client.PostAsJsonAsync("tools", new CreateToolDto(
            drill, null, null, await IdOfAsync(client, "tool-statuses", "доступний"),
            $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ReadAsync<ToolDto>();

        var missing = await client.PutAsJsonAsync($"tools/{tool.Id}",
            new UpdateToolDto(drill, null, null, tool.SerialNumber, 1500m, Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(tool.ToolStatusId, (await (await client.GetAsync($"tools/{tool.Id}")).ReadAsync<ToolDto>()).ToolStatusId);
    }
}
