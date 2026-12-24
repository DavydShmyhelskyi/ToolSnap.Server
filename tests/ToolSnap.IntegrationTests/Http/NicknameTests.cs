using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
using Application.Common.Interfaces;
using ToolSnap.Detection.Models;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Клички інструментів: хто задає, унікальність, запит розпізнавання, жовта позначка.</summary>
[Collection(ApiCollection.Name)]
public class NicknameTests(ApiFactory factory)
{
    private static readonly string Pixel =
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==";

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient WorkerClient, Guid Location);

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<Site> SiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, worker) = await company.AddUserAsync("worker");
        var location = await CreatedIdAsync(company.Client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(company.Client, "location-types", "склад"), null, 50, 30));
        return new Site(company, user, worker, location);
    }

    private static async Task<Guid> ToolAsync(Site site, Guid? model = null) =>
        await CreatedIdAsync(site.Company.Client, "tools", new CreateToolDto(
            await IdOfAsync(site.Company.Client, "tool-types", "дриль"), null, model,
            await IdOfAsync(site.Company.Client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 100m));

    private static SyncFileDto File(string kind = "photo") => new(kind, "p.png", "image/png", Pixel);

    private static SyncActionData TakeData(Site site, Guid tool) => new()
    {
        ToolId = tool,
        LocationId = site.Location,
        Latitude = 50,
        Longitude = 30
    };

    private static async Task<SyncActionResultDto> SyncAsync(HttpClient client, string type, SyncActionData data,
        DateTime? at = null, params SyncFileDto[] files)
    {
        var response = await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null,
            [new SyncActionDto(Guid.NewGuid(), type, at ?? DateTime.UtcNow, null, data, files)])))
            .ReadAsync<JsonElement>();
        var result = response.GetProperty("results")[0];
        return new SyncActionResultDto(result.GetProperty("status").GetString()!,
            result.TryGetProperty("error", out var error) ? error.GetString() : null);
    }

    private sealed record SyncActionResultDto(string Status, string? Error);

    private static async Task<List<AttentionFlagDto>> FlagsAsync(Site site, bool open = true) =>
        await (await site.Company.Client.GetAsync($"attention-flags?open={open}"))
            .ReadAsync<List<AttentionFlagDto>>();

    private async Task FinishDetectionAsync(Guid session, params Seen[] detections)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = new Domain.Models.PhotoSessions.PhotoSessionId(session);
        var job = await context.DetectionJobs.IgnoreQueryFilters().SingleAsync(j => j.PhotoSessionId == id);
        job.Succeed(JsonSerializer.Serialize(new { v = 1, detections }, JsonSerializerOptions.Web), DateTime.UtcNow);
        await context.SaveChangesAsync();
    }

    private sealed record Seen(string ToolType, string? Brand, string? Model, double Confidence, string? Nickname);

    private static Task<HttpResponseMessage> NameAsync(HttpClient client, Guid tool, string? nickname,
        bool inGemini = true, string? note = null) =>
        client.PutAsJsonAsync($"tools/{tool}/nickname", new ToolNicknameDto(nickname, note, inGemini));

    private async Task<string> PromptAsync(Guid companyId)
    {
        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(companyId);
        return await scope.ServiceProvider.GetRequiredService<DetectionPromptBuilder>()
            .BuildDetectionPromptAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Only_an_administrator_names_tools_and_names_are_unique_in_the_company()
    {
        var site = await SiteAsync();
        var other = await SiteAsync();
        var (first, second) = (await ToolAsync(site), await ToolAsync(site));
        var foreign = await ToolAsync(other);

        (await NameAsync(site.Company.Client, first, " Жовтий ")).EnsureSuccessStatusCode();
        var duplicate = await NameAsync(site.Company.Client, second, "жовтий");
        var byWorker = await NameAsync(site.WorkerClient, second, "свій");
        var across = await NameAsync(site.Company.Client, foreign, "чужий");
        var sameElsewhere = await NameAsync(other.Company.Client, foreign, "Жовтий");
        var tool = await (await site.WorkerClient.GetAsync($"tools/{first}")).ReadAsync<ToolDto>();

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, across.StatusCode);
        Assert.True(sameElsewhere.IsSuccessStatusCode);
        Assert.Equal(("Жовтий", true), (tool.Nickname, tool.NicknameInGemini));
    }

    [Fact]
    public async Task The_recognition_request_lists_marked_tools_and_follows_every_change()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        var name = $"nick-{Guid.NewGuid():N}"[..20];

        var before = await PromptAsync(site.Company.Owner.CompanyId);
        (await NameAsync(site.Company.Client, tool, name, note: "жовта стрічка")).EnsureSuccessStatusCode();
        var named = await PromptAsync(site.Company.Owner.CompanyId);
        (await NameAsync(site.Company.Client, tool, name, inGemini: false)).EnsureSuccessStatusCode();
        var hidden = await PromptAsync(site.Company.Owner.CompanyId);

        Assert.DoesNotContain(name, before);
        Assert.Contains(name, named);
        Assert.Contains("жовта стрічка", named);
        Assert.DoesNotContain(name, hidden);
    }

    [Fact]
    public async Task A_new_nickname_reaches_the_phone_with_the_next_sync()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        var first = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null, [])))
            .ReadAsync<SyncResponseDto>();

        (await NameAsync(site.Company.Client, tool, "Жовтий")).EnsureSuccessStatusCode();
        var next = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(first.Cursor, [])))
            .ReadAsync<SyncResponseDto>();

        Assert.False(next.Full);
        Assert.Equal("Жовтий", next.Changed.Tools.Single(t => t.Id == tool).Nickname);
    }

    [Theory]
    [InlineData("Синій", "nickname_mismatch")]
    [InlineData("жовтий", null)]
    [InlineData(null, null)]
    public async Task A_different_nickname_on_the_same_model_is_a_yellow_mark(string? seen, string? expected)
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var brand = $"brand-{Guid.NewGuid():N}";
        var title = $"model-{Guid.NewGuid():N}";
        var brandId = await CreatedIdAsync(client, "brands", new { title = brand });
        var modelId = await CreatedIdAsync(client, "models", new
        {
            title,
            brandId,
            toolTypeId = await IdOfAsync(client, "tool-types", "дриль")
        });
        var tool = await ToolAsync(site, modelId);
        (await NameAsync(client, tool, "Жовтий")).EnsureSuccessStatusCode();

        await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake, TakeData(site, tool), null, File());
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var session = await context.ActionEvidence.IgnoreQueryFilters()
                .Where(x => x.UserId == site.Worker.Id).Select(x => x.PhotoSessionId).SingleAsync();
            await FinishDetectionAsync(session!.Value, new Seen("дриль", brand, title, 0.95, seen));
        }

        var flags = await FlagsAsync(site);

        if (expected is null)
            Assert.Empty(flags);
        else
            Assert.Equal((expected, "yellow"), (Assert.Single(flags).Code, flags[0].Severity));
    }
}
