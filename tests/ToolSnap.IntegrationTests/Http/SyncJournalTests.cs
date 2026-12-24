using Application.Common.Interfaces.Queries;
using Application.Common.Interfaces.Repositories;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Очищення журналу змін: старий телефон отримує все заново, свіжий — лише зміни.</summary>
[Collection(ApiCollection.Name)]
public class SyncJournalTests(ApiFactory factory)
{
    private sealed record Titled(Guid Id, string Title);

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, long? cursor) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(cursor))).ReadAsync<SyncResponseDto>();

    private async Task<Guid> NewToolAsync(HttpClient client)
    {
        async Task<Guid> IdOf(string route, string title) =>
            (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

        return (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOf("tool-types", "дриль"), null, null, await IdOf("tool-statuses", "доступний"),
                $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ReadAsync<ToolDto>()).Id;
    }

    [Fact]
    public async Task After_a_purge_a_phone_with_an_old_cursor_gets_everything_again()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var stale = (await SyncAsync(client, null)).Cursor;
        var tool = await NewToolAsync(client);

        int deleted;
        using (var scope = factory.Services.CreateScope())
            deleted = await scope.ServiceProvider.GetRequiredService<ISyncJournal>()
                .PurgeAsync(DateTime.UtcNow.AddMinutes(1), CancellationToken.None);

        var old = await SyncAsync(client, stale);
        var fresh = await SyncAsync(client, old.Cursor);

        Assert.True(deleted > 0);
        Assert.True(old.Full);
        Assert.Contains(old.Changed.Tools, t => t.Id == tool);
        Assert.False(fresh.Full);
        Assert.Empty(fresh.Changed.Tools);

        // Після очищення нові зміни знову доходять поступово.
        var second = await NewToolAsync(client);
        var next = await SyncAsync(client, fresh.Cursor);
        Assert.False(next.Full);
        Assert.Equal(second, Assert.Single(next.Changed.Tools).Id);

        using var again = factory.Services.CreateScope();
        Assert.True(await again.ServiceProvider.GetRequiredService<ISyncQueries>()
            .PurgedThroughAsync(CancellationToken.None) > 0);
    }

    [Fact]
    public async Task Recent_changes_are_kept()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var cursor = (await SyncAsync(client, null)).Cursor;
        var tool = await NewToolAsync(client);

        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ISyncJournal>()
                .PurgeAsync(DateTime.UtcNow.AddDays(-62), CancellationToken.None);
        var response = await SyncAsync(client, cursor);

        Assert.False(response.Full);
        Assert.Contains(response.Changed.Tools, t => t.Id == tool);
    }

    [Fact]
    public async Task Changing_the_brand_of_a_model_reaches_the_tools_on_phones()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        async Task<Guid> CreateAsync(string route, object body) =>
            (await (await client.PostAsJsonAsync(route, body)).ReadAsync<Titled>()).Id;
        var type = await CreateAsync("tool-types", new CreateToolTypeDto($"Тип {Guid.NewGuid():N}"));
        var (first, second) = (await CreateAsync("brands", new CreateBrandDto($"А {Guid.NewGuid():N}")),
            await CreateAsync("brands", new CreateBrandDto($"Б {Guid.NewGuid():N}")));
        var model = await CreateAsync("models", new CreateModelDto("Модель", first, type));
        var status = (await (await client.GetAsync("tool-statuses")).ReadAsync<List<Titled>>())[0].Id;
        var tool = (await (await client.PostAsJsonAsync("tools", new CreateToolDto(type, first, model, status, null)))
            .ReadAsync<ToolDto>()).Id;
        var before = (await SyncAsync(client, null)).Cursor;

        (await client.PutAsJsonAsync($"models/{model}", new UpdateModelDto("Модель", second, type))).EnsureSuccessStatusCode();

        var changed = Assert.Single((await SyncAsync(client, before)).Changed.Tools);
        Assert.Equal((tool, second), (changed.Id, changed.BrandId));
    }
}
