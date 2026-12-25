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

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Фото як доказ дії та позначки «потребує уваги».</summary>
[Collection(ApiCollection.Name)]
public class EvidenceTests(ApiFactory factory)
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

    private static async Task<Guid> SessionAsync(HttpClient client, bool withPhoto = true)
    {
        var session = await CreatedIdAsync(client, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(client, "action-types", "take")));
        if (withPhoto)
        {
            using var form = new MultipartFormDataContent { { new StringContent(session.ToString()), "PhotoSessionId" } };
            var file = new ByteArrayContent(Convert.FromBase64String(Pixel));
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(file, "File", "photo.png");
            (await client.PostAsync("photos-for-detection", form)).EnsureSuccessStatusCode();
        }

        return session;
    }

    [Fact]
    public async Task An_administrator_cannot_delete_a_photo_that_proves_an_action()
    {
        var site = await SiteAsync();
        var (used, unused) = (await SessionAsync(site.WorkerClient), await SessionAsync(site.WorkerClient));
        (await TakeDirectAsync(site.WorkerClient, site, await ToolAsync(site), used, site.Worker.Id)).EnsureSuccessStatusCode();
        async Task<HttpResponseMessage> DeleteAsync(Guid session)
        {
            var photos = await (await site.Company.Client.GetAsync("photos-for-detection")).ReadAsync<List<PhotoForDetectionDto>>();
            return await site.Company.Client.DeleteAsync(
                $"photos-for-detection/{photos.Single(p => p.PhotoSessionId == session).Id}");
        }

        var locked = await DeleteAsync(used);

        Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
        Assert.Contains("photos_locked", await locked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NoContent, (await DeleteAsync(unused)).StatusCode);
    }

    [Fact]
    public async Task Simultaneous_uploads_do_not_pass_the_session_limit()
    {
        var site = await SiteAsync();
        var session = await SessionAsync(site.WorkerClient);
        async Task<HttpStatusCode> UploadAsync()
        {
            using var form = new MultipartFormDataContent { { new StringContent(session.ToString()), "PhotoSessionId" } };
            var file = new ByteArrayContent(Convert.FromBase64String(Pixel));
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            form.Add(file, "File", "photo.png");
            return (await site.WorkerClient.PostAsync("photos-for-detection", form)).StatusCode;
        }

        // Одне фото вже є, межа — двадцять.
        var answers = await Task.WhenAll(Enumerable.Range(0, 24).Select(_ => UploadAsync()));

        Assert.Equal(19, answers.Count(a => a is HttpStatusCode.OK or HttpStatusCode.Created));
    }

    private static async Task<HttpResponseMessage> TakeDirectAsync(HttpClient client, Site site, Guid tool,
        Guid session, Guid userId) =>
        await client.PostAsJsonAsync("tool-assignments", new CreateToolAssignmentDto(
            await CreatedIdAsync(client, "detected-tools", new CreateDetectedToolDto(
                session, await IdOfAsync(client, "tool-types", "дриль"), null, null, null, 0.9f, false)),
            tool, userId, site.Location));

    [Fact]
    public async Task A_worker_cannot_act_without_their_own_unused_photo()
    {
        var site = await SiteAsync();

        var noPhoto = await TakeDirectAsync(site.WorkerClient, site, await ToolAsync(site),
            await SessionAsync(site.WorkerClient, withPhoto: false), site.Worker.Id);
        // У чужу сесію працівник не додає інструмент, а доданий адміністратором там не використає.
        var foreignSession = await SessionAsync(site.Company.Client);
        var drill = await IdOfAsync(site.Company.Client, "tool-types", "дриль");
        var foreignDetected = new CreateDetectedToolDto(foreignSession, drill, null, null, null, 0.9f, false);
        var added = await site.WorkerClient.PostAsJsonAsync("detected-tools", foreignDetected);
        var foreign = await site.WorkerClient.PostAsJsonAsync("tool-assignments", new CreateToolAssignmentDto(
            await CreatedIdAsync(site.Company.Client, "detected-tools", foreignDetected),
            await ToolAsync(site), site.Worker.Id, site.Location));
        var used = await SessionAsync(site.WorkerClient);
        var first = await TakeDirectAsync(site.WorkerClient, site, await ToolAsync(site), used, site.Worker.Id);
        var assignment = await first.ReadAsync<ToolAssignmentDto>();
        var reused = await site.WorkerClient.PatchAsJsonAsync($"tool-assignments/{assignment.Id}/return",
            new ReturnToolAssignmentDto(site.Location, assignment.TakenDetectedToolId));
        var offline = await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake,
            TakeData(site, await ToolAsync(site)));

        Assert.Equal(HttpStatusCode.BadRequest, noPhoto.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, added.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, reused.StatusCode);
        Assert.Equal("rejected", offline.Status);
        Assert.Contains("фото", offline.Error);
    }

    [Fact]
    public async Task The_panel_may_issue_without_photo_and_it_is_marked()
    {
        var site = await SiteAsync();

        var taken = await (await TakeDirectAsync(site.Company.Client, site, await ToolAsync(site),
            await SessionAsync(site.Company.Client, withPhoto: false), site.Worker.Id)).ReadAsync<ToolAssignmentDto>();

        var flag = Assert.Single(await FlagsAsync(site));
        Assert.Equal(("from_panel", "tool_assignment", taken.Id), (flag.Code, flag.SubjectType, flag.SubjectId));
    }

    [Fact]
    public async Task The_session_list_says_who_photographed_which_tool()
    {
        var site = await SiteAsync();
        var fromPanel = await ToolAsync(site);
        var session = await SessionAsync(site.Company.Client, withPhoto: false);
        (await TakeDirectAsync(site.Company.Client, site, fromPanel, session, site.Worker.Id)).EnsureSuccessStatusCode();
        var fromPhone = await ToolAsync(site);
        await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake, TakeData(site, fromPhone), null, File());

        var sessions = await (await site.Company.Client.GetAsync("photo-sessions"))
            .ReadAsync<List<PhotoSessionDto>>();

        var panel = sessions.Single(s => s.Id == session);
        Assert.Equal(fromPanel, panel.ToolId);
        Assert.NotNull(panel.UserId);
        var phone = sessions.Single(s => s.ToolId == fromPhone);
        Assert.Equal(site.Worker.Id, phone.UserId);
        Assert.Null(phone.VehicleId);
    }

    [Fact]
    public async Task A_portion_and_picked_sessions_carry_the_same_subjects_as_the_whole_list()
    {
        var site = await SiteAsync();
        for (var i = 0; i < 3; i++)
            await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake,
                TakeData(site, await ToolAsync(site)), null, File());
        var admin = site.Company.Client;
        Task<List<PhotoSessionDto>> ReadAsync(HttpResponseMessage response) =>
            response.ReadAsync<List<PhotoSessionDto>>();

        var whole = (await ReadAsync(await admin.GetAsync("photo-sessions")))
            .OrderByDescending(s => s.CreatedAt).ThenBy(s => s.Id).ToList();
        var portion = await admin.GetAsync("photo-sessions?_from=1&_take=2&_sort=createdAt&_order=DESC");
        var picked = await ReadAsync(await admin.GetAsync($"photo-sessions?ids={whole[2].Id}&ids={whole[0].Id}"));
        var filtered = await ReadAsync(await admin.GetAsync(
            $"photo-sessions?_from=0&_take=10&_sort=createdAt&toolId={whole[0].ToolId}"));

        Assert.EndsWith($"/{whole.Count}", portion.Content.Headers.GetValues("Content-Range").Single());
        Assert.Equal(whole.Skip(1).Take(2), await ReadAsync(portion));
        Assert.Equal(new[] { whole[0], whole[2] }.OrderBy(s => s.Id), picked.OrderBy(s => s.Id));
        Assert.All(whole, s => Assert.NotNull(s.ToolId));
        Assert.Equal(whole[0], Assert.Single(filtered));
    }

    [Theory]
    [InlineData("far_from_location")]
    [InlineData("no_location")]
    [InlineData("mock_location")]
    [InlineData("time_gap")]
    [InlineData("manual")]
    [InlineData("low_quality")]
    public async Task Each_doubtful_fact_gets_its_own_mark(string code)
    {
        var site = await SiteAsync();
        var data = TakeData(site, await ToolAsync(site));
        data = code switch
        {
            "far_from_location" => data with { Latitude = 50.01 },
            "no_location" => data with { Latitude = null, Longitude = null },
            "mock_location" => data with { IsMocked = true },
            "manual" => data with { Manual = true },
            "low_quality" => data with { LowQuality = true },
            _ => data
        };
        var at = code == "time_gap" ? DateTime.UtcNow.AddDays(-2) : DateTime.UtcNow;

        var result = await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake, data, at, File());

        Assert.Equal("applied", result.Status);
        var flags = await FlagsAsync(site);
        // Без Gemini звірка ще в черзі й у відкритих позначках не показується.
        Assert.Equal(code, Assert.Single(flags).Code);
        var evidence = await (await site.Company.Client.GetAsync(
                $"attention-flags/evidence/tool_assignment/{flags[0].SubjectId}"))
            .ReadAsync<List<ActionEvidenceDto>>();
        Assert.Equal(at, evidence[0].ClientAt!.Value, TimeSpan.FromSeconds(1));
        Assert.Equal(DateTime.UtcNow, evidence[0].ReceivedAt, TimeSpan.FromMinutes(1));
    }

    private async Task FinishDetectionAsync(Guid session, params Seen[] detections)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = new Domain.Models.PhotoSessions.PhotoSessionId(session);
        var job = await context.DetectionJobs.IgnoreQueryFilters().SingleAsync(j => j.PhotoSessionId == id);
        job.Succeed(JsonSerializer.Serialize(new { v = 1, detections }, JsonSerializerOptions.Web), DateTime.UtcNow);
        await context.SaveChangesAsync();
    }

    private sealed record Seen(string ToolType, string? Brand, string? Model, double Confidence, bool RedFlagged = false);

    [Theory]
    [InlineData("пила", "exact", 0.95, "wrong_tool")]
    [InlineData("дриль", "other", 0.95, "wrong_model")]
    [InlineData("дриль", "other", 0.40, "unsure_model")]
    [InlineData("дриль", "exact", 0.40, "unsure_model")]
    [InlineData("дриль", "exact", 0.95, null)]
    public async Task The_chosen_tool_is_checked_against_the_server_recognition(
        string type, string model, double confidence, string? expected)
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

        // Дія без розпізнавання: сервер сам ставить його в чергу.
        await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake, TakeData(site, tool), null, File());
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var pending = await context.AttentionFlags.IgnoreQueryFilters().AsNoTracking()
                .Where(f => f.Code == "verify_pending")
                .Join(context.ActionEvidence.IgnoreQueryFilters()
                        .Where(x => x.UserId == site.Worker.Id), f => f.SubjectId, x => x.SubjectId,
                    (f, x) => x.PhotoSessionId)
                .SingleAsync();
            await FinishDetectionAsync(pending!.Value,
                new Seen(type, brand, model == "exact" ? title : "зовсім інша", confidence));
        }

        var flags = await FlagsAsync(site);

        if (expected is null)
            Assert.Empty(flags);
        else
            Assert.Equal(expected, Assert.Single(flags).Code);
    }

    [Fact]
    public async Task Without_a_free_detection_limit_the_action_is_marked_not_verified()
    {
        var site = await SiteAsync();
        using (var scope = factory.Services.CreateScope())
        {
            var limits = scope.ServiceProvider
                .GetRequiredService<Application.Common.Interfaces.Repositories.IDetectionLimits>();
            await limits.SetCompanyAsync(site.Company.Owner.CompanyId, 0, CancellationToken.None);
        }

        await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake, TakeData(site, await ToolAsync(site)), null, File());

        Assert.Equal("not_verified", Assert.Single(await FlagsAsync(site)).Code);
    }

    [Fact]
    public async Task A_vehicle_needs_all_sides_and_the_counter_value()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var category = (await (await client.GetAsync("vehicle-categories")).ReadAsync<List<JsonElement>>())
            .First(c => c.GetProperty("usageUnit").GetString() == "Kilometers").GetProperty("id").GetGuid();
        var status = await IdOfAsync(client, "vehicle-statuses", "в роботі");
        var vehicle = await CreatedIdAsync(client, "vehicles", new CreateVehicleDto(
            category, status, null, null, $"AA{Random.Shared.Next(1000, 9999)}EV", null, 2020, 100m));
        SyncActionData Data(int? usage) => new()
        {
            VehicleId = vehicle,
            LocationId = site.Location,
            Latitude = 50,
            Longitude = 30,
            Usage = usage
        };
        var sides = new[] { File("front"), File("back"), File("left"), File("right"), File("dashboard") };

        var noDashboard = await SyncAsync(site.WorkerClient, SyncActionTypes.VehicleTake, Data(100), null, sides[..4]);
        var noUsage = await SyncAsync(site.WorkerClient, SyncActionTypes.VehicleTake, Data(null), null, sides);
        var accepted = await SyncAsync(site.WorkerClient, SyncActionTypes.VehicleTake, Data(100), null, sides);

        Assert.Contains("панель", noDashboard.Error);
        Assert.Contains("пробіг", noUsage.Error);
        Assert.Equal("applied", accepted.Status);
        // Техніку з Gemini не звіряємо.
        Assert.Empty(await FlagsAsync(site));
    }

    [Fact]
    public async Task A_reviewed_mark_leaves_the_list_but_stays_in_the_card()
    {
        var site = await SiteAsync();
        await SyncAsync(site.WorkerClient, SyncActionTypes.ToolTake,
            TakeData(site, await ToolAsync(site)) with { Manual = true }, null, File());
        var flag = Assert.Single(await FlagsAsync(site));
        var stranger = await TestCompany.RegisterAsync(factory);

        var byStranger = await stranger.Client.PatchAsJsonAsync($"attention-flags/{flag.Id}/review",
            new ReviewAttentionFlagDto("чуже"));
        var byWorker = await site.WorkerClient.PatchAsJsonAsync($"attention-flags/{flag.Id}/review",
            new ReviewAttentionFlagDto("сам"));
        var strangerEvidence = await (await stranger.Client.GetAsync(
            $"attention-flags/evidence/tool_assignment/{flag.SubjectId}")).ReadAsync<List<ActionEvidenceDto>>();
        (await site.Company.Client.PatchAsJsonAsync($"attention-flags/{flag.Id}/review",
            new ReviewAttentionFlagDto("перевірив, усе гаразд"))).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, byStranger.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Empty(strangerEvidence);
        Assert.Empty(await FlagsAsync(site));
        var kept = Assert.Single(await FlagsAsync(site, open: false), f => f.Id == flag.Id);
        Assert.Equal("перевірив, усе гаразд", kept.ReviewComment);
        Assert.Equal(site.Company.Owner.Id, kept.ReviewedByUserId);
        Assert.NotNull(kept.ReviewedByName);
    }
}
