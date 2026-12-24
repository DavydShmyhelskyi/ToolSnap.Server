using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Controllers;
using Api.DTOs;
using Api.Services;
using Application.Common.Interfaces.Repositories;
using Application.Common.Settings;
using Application.Entities.Sync;
using Domain.Models.Detection;
using Domain.Models.Evidence;
using Domain.Models.Notifications;
using Domain.Models.PhotoChecks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ToolSnap.Detection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Перевірка фото видач і повернень: іде після дії, нічого не блокує, двічі ті самі фото не надсилає, а про
/// невідповідність чи пошкодження вирішує адміністратор. Gemini підмінено.
/// </summary>
[Collection(ApiCollection.Name)]
public class PhotoCheckTests(ApiFactory factory)
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Відповідає окремо на розпізнавання й на порівняння та рахує обидва.</summary>
    private sealed class FakeGemini : HttpMessageHandler
    {
        public int Recognitions, Comparisons;
        public int Calls => Recognitions + Comparisons;
        public bool Down;
        public string Seen = "дриль";
        public string Findings = "[]";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var body = await request.Content!.ReadAsStringAsync(ct);
            if (Down) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            var compare = body.Contains("BEFORE:");
            if (compare) Comparisons++;
            else Recognitions++;
            var text = compare
                ? $$"""{"differences":"","comparable":true,"findings":{{Findings}}}"""
                : $$"""{"detections":[{"toolType":"{{Seen}}","brand":null,"model":null,"confidence":0.95,"redFlagged":false}]}""";
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    candidates = new[] { new { content = new { parts = new[] { new { text } } } } }
                })
            };
        }
    }

    private sealed record Site(TestCompany Company, HttpClient Admin, UserDto Worker, HttpClient Phone, Guid Location,
        Guid Tool, WebApplicationFactory<Program> App, FakeGemini Gemini) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private static async Task<Guid> ToolAsync(HttpClient client) => await CreatedIdAsync(client, "tools",
        new CreateToolDto(await IdOfAsync(client, "tool-types", "дриль"), null, null,
            await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m));

    /// <param name="paid">Перевіряти підписку; компанія має її на добу.</param>
    private async Task<Site> SiteAsync(bool paid = false)
    {
        // Чужі записи зі спільної тестової бази не повинні потрапити в наш прохід.
        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.PhotoChecks.IgnoreQueryFilters().Where(x => x.Status == PhotoCheckStatuses.Waiting)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, PhotoCheckStatuses.Unverified));
            await context.DetectionJobs.IgnoreQueryFilters()
                .Where(x => x.Status == DetectionJobStatuses.Queued || x.Status == DetectionJobStatuses.Processing)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, DetectionJobStatuses.Dead));
        }

        var gemini = new FakeGemini();
        var app = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection",
                new Npgsql.NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString)
                { ConnectionIdleLifetime = 2, ConnectionPruningInterval = 1 }.ConnectionString);
            builder.UseSetting("Detection:WaitSeconds", "0");
            builder.UseSetting("Subscription:Enforce", paid ? "true" : "false");
            builder.ConfigureTestServices(s => s.AddHttpClient<GeminiService>()
                .ConfigurePrimaryHttpMessageHandler(() => gemini));
        });
        HttpClient Through(HttpClient signedIn)
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
            return client;
        }

        var company = await TestCompany.RegisterAsync(factory);
        if (paid) await SubscriptionAsync(company.Owner.CompanyId, DateTime.UtcNow.AddDays(1));
        var (user, phone) = await company.AddUserAsync("worker");
        var admin = Through(company.Client);
        await admin.PutAsJsonAsync("modules/tool_qr", new SetCompanyModuleDto(true));
        var location = await CreatedIdAsync(admin, "locations", new CreateLocationDto(
            "Склад", await IdOfAsync(admin, "location-types", "склад"), null, 50, 30));
        return new Site(company, admin, user, Through(phone), location, await ToolAsync(admin), app, gemini);
    }

    private async Task SubscriptionAsync(Guid companyId, DateTime until)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await context.Subscriptions.IgnoreQueryFilters().Where(s => s.CompanyId == companyId).ExecuteDeleteAsync();
        context.Subscriptions.Add(Domain.Models.Subscriptions.Subscription.New(companyId, until));
        await context.SaveChangesAsync();
    }

    [Fact]
    public async Task Without_a_subscription_a_return_is_accepted_but_does_not_call_ai()
    {
        await using var site = await SiteAsync(paid: true);
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        await CheckAsync(site);
        var paid = site.Gemini.Calls;
        Assert.True(paid > 0);

        await SubscriptionAsync(site.Company.Owner.CompanyId, DateTime.UtcNow.AddDays(-60));
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolReturn));
        await CheckAsync(site);

        Assert.Equal(paid, site.Gemini.Calls);
    }

    [Fact]
    public async Task Photos_cannot_be_added_once_they_were_used_or_weigh_too_much()
    {
        await using var site = await SiteAsync();
        async Task<HttpStatusCode> AddAsync(Guid session, byte[] photo)
        {
            var file = new ByteArrayContent(photo);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return (await site.Phone.PostAsync("photos-for-detection", new MultipartFormDataContent
            { { new StringContent(session.ToString()), "PhotoSessionId" }, { file, "File", "p.png" } })).StatusCode;
        }

        var take = await ActionAsync(site, SyncActionTypes.ToolTake, "ai");
        await DoAsync(site, take);
        Assert.Equal(HttpStatusCode.Conflict, await AddAsync(take.Data!.PhotoSessionId!.Value, Shot()));

        var fresh = await CreatedIdAsync(site.Phone, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(site.Phone, "action-types", "take")));
        byte[] heavy = [.. Shot(), .. new byte[9 * 1024 * 1024]];
        for (var i = 0; i < 4; i++)
            Assert.Equal(HttpStatusCode.Created, await AddAsync(fresh, heavy));
        Assert.Equal(HttpStatusCode.BadRequest, await AddAsync(fresh, heavy));
        Assert.Equal(HttpStatusCode.Created, await AddAsync(fresh, Shot()));
    }

    /// <summary>Знімок, відмінний від інших: сервер дивиться лише на початок файлу.</summary>
    private static byte[] Shot(string? seed = null) =>
        [.. Png, .. seed is null ? Guid.NewGuid().ToByteArray() : System.Text.Encoding.UTF8.GetBytes(seed)];

    /// <param name="way"><c>ai</c> — розпізнано онлайн, <c>qr</c> — за наліпкою, <c>manual</c> — вручну.</param>
    private static async Task<SyncActionDto> ActionAsync(Site site, string type, string way = "manual",
        byte[]? photo = null, Guid? tool = null)
    {
        photo ??= Shot();
        var data = new SyncActionData
        { ToolId = tool ?? site.Tool, LocationId = site.Location, Latitude = 50, Longitude = 30, ViaQr = way == "qr", Manual = way == "manual" };
        if (way != "ai")
            return new SyncActionDto(Guid.NewGuid(), type, DateTime.UtcNow, null, data,
                [new SyncFileDto("photo", "p.png", "image/png", Convert.ToBase64String(photo))]);

        var session = await CreatedIdAsync(site.Phone, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(site.Phone, "action-types", type == SyncActionTypes.ToolTake ? "take" : "return")));
        var file = new ByteArrayContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        (await site.Phone.PostAsync("photos-for-detection", new MultipartFormDataContent
        { { new StringContent(session.ToString()), "PhotoSessionId" }, { file, "File", "p.png" } })).EnsureSuccessStatusCode();
        await site.Phone.PostAsync($"photos-for-detection/detect/{session}?wait=0", null);
        await Recognizer(site).RunOnceAsync(CancellationToken.None);
        return new SyncActionDto(Guid.NewGuid(), type, DateTime.UtcNow, null,
            data with { PhotoSessionId = session, Confidence = 0.95f }, []);
    }

    private static async Task DoAsync(Site site, SyncActionDto action)
    {
        var response = await (await site.Phone.PostAsJsonAsync("sync", new SyncRequestDto(null, [action])))
            .ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", response.Results.Single().Status);
    }

    private static DetectionJobProcessor Recognizer(Site site) => new(
        site.App.Services.GetRequiredService<IServiceScopeFactory>(), new DetectionSettings { HeartbeatSeconds = 1 },
        NullLogger<DetectionJobProcessor>.Instance);

    /// <summary>Кілька проходів обох обробників: перевірка чекає на розпізнавання, тож годинник зсуваємо.</summary>
    private static async Task CheckAsync(Site site, TimeSpan? later = null)
    {
        var job = new PhotoCheckJob(site.App.Services.GetRequiredService<IServiceScopeFactory>(),
            new NotificationSettings(), NullLogger<PhotoCheckJob>.Instance);
        var now = DateTime.UtcNow + (later ?? TimeSpan.Zero);
        for (var pass = 0; pass < 6; pass++)
        {
            await job.RunOnceAsync(CancellationToken.None, now);
            await Recognizer(site).RunOnceAsync(CancellationToken.None, now);
            now += TimeSpan.FromSeconds(31);
        }
    }

    private static async Task<List<PhotoCheckDto>> ChecksAsync(HttpClient client, bool open = false) =>
        await (await client.GetAsync($"photo-checks?open={open}")).ReadAsync<List<PhotoCheckDto>>();

    private static async Task<List<string>> FlagsAsync(Site site) =>
        (await (await site.Admin.GetAsync("attention-flags?open=true")).ReadAsync<List<AttentionFlagDto>>())
        .Select(f => f.Code).Where(c => c != AttentionCodes.Manual).ToList();

    private async Task LimitAsync(Site site, int limit)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<IDetectionLimits>()
            .SetCompanyAsync(site.Company.Owner.CompanyId, limit, CancellationToken.None);
    }

    private async Task<List<NotificationOutboxItem>> QueuedAsync(Guid userId)
    {
        using var scope = factory.Services.CreateScope();
        var id = new Domain.Models.Users.UserId(userId);
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().Where(x => x.UserId == id && x.Kind == OutboxKinds.PhotoCheck).ToListAsync();
    }

    /// <summary>Скільки викликів коштує кожна дія: перше фото порівнювати нема з чим.</summary>
    [Theory]
    [InlineData("ai")]
    [InlineData("qr")]
    [InlineData("manual")]
    public async Task Every_way_of_taking_and_returning_is_checked_with_the_same_number_of_calls(string way)
    {
        await using var site = await SiteAsync();
        async Task<(int, int)> CostAsync(string type)
        {
            var (recognitions, comparisons) = (site.Gemini.Recognitions, site.Gemini.Comparisons);
            await DoAsync(site, await ActionAsync(site, type, way));
            await CheckAsync(site);
            return (site.Gemini.Recognitions - recognitions, site.Gemini.Comparisons - comparisons);
        }

        Assert.Equal((1, 0), await CostAsync(SyncActionTypes.ToolTake));
        Assert.Equal((1, 1), await CostAsync(SyncActionTypes.ToolReturn));
        Assert.Equal((1, 1), await CostAsync(SyncActionTypes.ToolTake));

        var checks = await ChecksAsync(site.Admin);
        Assert.Equal(3, checks.Count);
        Assert.All(checks, c => Assert.Equal((PhotoCheckStatuses.Clean, site.Worker.Id), (c.Status, c.UserId)));
        // Фото повернення порівняно з видачею, а нова видача — з цим поверненням.
        Assert.Equal([checks[1].PhotoSessionId, checks[2].PhotoSessionId, null],
            checks.Select(c => c.PreviousSessionId));
        Assert.Empty(await FlagsAsync(site));
        Assert.Empty(await ChecksAsync(site.Admin, open: true));
        Assert.Empty(await QueuedAsync(site.Company.Owner.Id));
        // Перевірки входять у денний ліміт разом із розпізнаваннями.
        using var scope = site.App.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>()
            .UseCompany(site.Company.Owner.CompanyId);
        Assert.Equal(site.Gemini.Calls, await scope.ServiceProvider.GetRequiredService<IDetectionJobs>()
            .CountCreatedSinceAsync(DateTime.UtcNow.AddHours(-1), CancellationToken.None));
    }

    [Fact]
    public async Task A_different_tool_in_the_photo_is_reported_and_only_the_administrator_decides()
    {
        await using var site = await SiteAsync();
        site.Gemini.Seen = "пила";
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        // Дію вже прийнято, а Gemini ще не питали.
        Assert.Equal(0, site.Gemini.Calls);
        Assert.Equal(PhotoCheckStatuses.Waiting, Assert.Single(await ChecksAsync(site.Admin)).Status);
        var tool = await (await site.Admin.GetAsync($"tools/{site.Tool}")).Content.ReadAsStringAsync();
        var debts = await (await site.Admin.GetAsync("tool-valuations/liabilities")).Content.ReadAsStringAsync();

        await CheckAsync(site);

        var check = Assert.Single(await ChecksAsync(site.Admin, open: true));
        Assert.True(check.Mismatch);
        Assert.Contains("пила", check.SeenTool);
        Assert.Contains(AttentionCodes.WrongTool, await FlagsAsync(site));
        var push = Assert.Single(await QueuedAsync(site.Company.Owner.Id));
        Assert.Equal(("На фото інший інструмент", "/photo-checks"), (push.Title, push.Route));
        Assert.Contains(site.Worker.FullName, push.Body);
        // Фото, які треба показати поруч із рішенням, доступні адміністратору.
        Assert.Single((await (await site.Admin.GetAsync($"photos-for-detection/session/{check.PhotoSessionId}/files"))
            .ReadAsync<JsonElement>()).EnumerateArray());

        var stranger = await TestCompany.RegisterAsync(factory);
        var url = $"photo-checks/{check.Id}/decide";
        var decision = new DecidePhotoCheckDto(true, "справді інша");
        Assert.Equal(HttpStatusCode.Forbidden, (await site.Phone.PatchAsJsonAsync(url, decision)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.Client.PatchAsJsonAsync(url, decision)).StatusCode);
        Assert.Empty(await ChecksAsync(stranger.Client));
        var decided = await (await site.Admin.PatchAsJsonAsync(url, decision)).ReadAsync<PhotoCheckDto>();
        Assert.Equal(("confirmed", "справді інша"), (decided.Decision, decided.DecisionNote));
        Assert.Equal(HttpStatusCode.Conflict,
            (await site.Admin.PatchAsJsonAsync(url, new DecidePhotoCheckDto(false, null))).StatusCode);

        Assert.Empty(await ChecksAsync(site.Admin, open: true));
        // Та сама невідповідність не лишається ще й позначкою, яку треба переглянути окремо.
        Assert.DoesNotContain(AttentionCodes.WrongTool, await FlagsAsync(site));
        Assert.Equal(tool, await (await site.Admin.GetAsync($"tools/{site.Tool}")).Content.ReadAsStringAsync());
        Assert.Equal(debts, await (await site.Admin.GetAsync("tool-valuations/liabilities")).Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(0.9, true)]
    [InlineData(0.3, false)]
    public async Task New_damage_since_the_previous_photo_is_reported_when_it_is_likely(double confidence, bool reported)
    {
        await using var site = await SiteAsync();
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        await CheckAsync(site);
        site.Gemini.Findings = $$"""[{"uk":"Тріщина на корпусі","en":"A crack on the body","confidence":{{confidence.ToString(System.Globalization.CultureInfo.InvariantCulture)}}}]""";
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolReturn));
        await CheckAsync(site);

        var check = (await ChecksAsync(site.Admin)).Single(c => c.Action == "return");
        Assert.Equal(reported ? PhotoCheckStatuses.Attention : PhotoCheckStatuses.Clean, check.Status);
        Assert.Equal(reported, check.Damaged);
        // Непевну знахідку теж видно, але вона нікого не турбує.
        Assert.Equal("Тріщина на корпусі", Assert.Single(check.Findings).Uk);
        var pushes = await QueuedAsync(site.Company.Owner.Id);
        Assert.Equal(reported ? 1 : 0, pushes.Count);
        if (reported) Assert.Contains("Тріщина на корпусі", pushes[0].Body);
        Assert.Empty(await (await site.Admin.GetAsync("damage-reports")).ReadAsync<List<DamageReportDto>>());
        var rejected = await site.Admin.PatchAsJsonAsync($"photo-checks/{check.Id}/decide", new DecidePhotoCheckDto(false, null));
        Assert.Equal(reported ? HttpStatusCode.OK : HttpStatusCode.Conflict, rejected.StatusCode);
    }

    [Fact]
    public async Task An_outage_of_the_service_does_not_use_up_the_daily_limit()
    {
        await using var site = await SiteAsync();
        await LimitAsync(site, 3);
        site.Gemini.Down = true;
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));

        // Пауза між повторами росте, тож за кілька годин їх набирається більше, ніж дозволяє ліміт.
        for (var hour = 0; hour < 8; hour++) await CheckAsync(site, TimeSpan.FromHours(hour));

        using var scope = site.App.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>()
            .UseCompany(site.Company.Owner.CompanyId);
        Assert.Equal(1, await scope.ServiceProvider.GetRequiredService<IDetectionJobs>()
            .CountCreatedSinceAsync(DateTime.UtcNow.AddDays(-1), CancellationToken.None));
        site.Gemini.Down = false;
        await CheckAsync(site, TimeSpan.FromHours(12));
        Assert.Equal(PhotoCheckStatuses.Clean, Assert.Single(await ChecksAsync(site.Admin)).Status);
    }

    [Fact]
    public async Task When_the_daily_limit_is_used_up_the_action_passes_and_is_checked_the_next_day()
    {
        await using var site = await SiteAsync();
        await LimitAsync(site, 2);
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        await CheckAsync(site);
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolReturn));
        await CheckAsync(site);

        // Другий виклик пішов на розпізнавання, на порівняння ліміту вже немає.
        Assert.Equal((2, 0), (site.Gemini.Recognitions, site.Gemini.Comparisons));
        var waiting = (await ChecksAsync(site.Admin)).Single(c => c.Action == "return");
        Assert.Equal((PhotoCheckStatuses.Waiting, PhotoCheckWaits.Limit), (waiting.Status, waiting.WaitReason));
        Assert.Contains(AttentionCodes.NotVerified, await FlagsAsync(site));
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        await CheckAsync(site);
        Assert.Equal(2, site.Gemini.Calls);

        // Завтра ліміт новий; у тесті його просто збільшено.
        await LimitAsync(site, 50);
        await CheckAsync(site, TimeSpan.FromDays(1));

        Assert.All(await ChecksAsync(site.Admin), c => Assert.Equal(PhotoCheckStatuses.Clean, c.Status));
        Assert.Empty(await FlagsAsync(site));
        Assert.Equal((3, 2), (site.Gemini.Recognitions, site.Gemini.Comparisons));
    }

    [Fact]
    public async Task When_gemini_is_down_the_action_passes_and_is_checked_later()
    {
        await using var site = await SiteAsync();
        site.Gemini.Down = true;
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake));
        await CheckAsync(site);

        var waiting = Assert.Single(await ChecksAsync(site.Admin));
        Assert.Equal((PhotoCheckStatuses.Waiting, PhotoCheckWaits.Unavailable), (waiting.Status, waiting.WaitReason));
        Assert.Equal([AttentionCodes.NotVerified], await FlagsAsync(site));

        site.Gemini.Down = false;
        await CheckAsync(site, TimeSpan.FromHours(1));

        Assert.Equal(PhotoCheckStatuses.Clean, Assert.Single(await ChecksAsync(site.Admin)).Status);
        Assert.Empty(await FlagsAsync(site));
        Assert.Equal(1, site.Gemini.Calls);
    }

    [Fact]
    public async Task Several_tools_in_one_photo_cost_one_recognition_and_one_comparison()
    {
        await using var site = await SiteAsync();
        var tools = new[] { site.Tool, await ToolAsync(site.Admin), await ToolAsync(site.Admin) };
        async Task DoAllAsync(string type)
        {
            var first = await ActionAsync(site, type, "ai");
            foreach (var tool in tools)
                await DoAsync(site, first with { Id = Guid.NewGuid(), Data = first.Data with { ToolId = tool } });
            await CheckAsync(site);
        }

        await DoAllAsync(SyncActionTypes.ToolTake);
        Assert.Equal((1, 0), (site.Gemini.Recognitions, site.Gemini.Comparisons));
        site.Gemini.Findings = """[{"uk":"Дриль: тріщина","en":"Drill: a crack","confidence":0.9}]""";
        await DoAllAsync(SyncActionTypes.ToolReturn);

        Assert.Equal((2, 1), (site.Gemini.Recognitions, site.Gemini.Comparisons));
        Assert.Equal(3, (await ChecksAsync(site.Admin, open: true)).Count);
        // Чий саме корпус тріснув, за одним порівнянням не сказати: сповіщення одне й називає всі три.
        var push = Assert.Single(await QueuedAsync(site.Company.Owner.Id));
        foreach (var tool in tools)
        {
            var serial = (await (await site.Admin.GetAsync($"tools/{tool}")).ReadAsync<JsonElement>())
                .GetProperty("serialNumber").GetString()!;
            Assert.Contains(serial, push.Body);
        }
    }

    [Fact]
    public async Task The_same_photos_are_never_sent_twice()
    {
        await using var site = await SiteAsync();
        var (before, after) = (Shot("before"), Shot("after"));
        var take = await ActionAsync(site, SyncActionTypes.ToolTake, photo: before);
        await DoAsync(site, take);
        await CheckAsync(site);
        var back = await ActionAsync(site, SyncActionTypes.ToolReturn, photo: after);
        await DoAsync(site, back);
        await CheckAsync(site);
        Assert.Equal((2, 1), (site.Gemini.Recognitions, site.Gemini.Comparisons));

        // Телефон надіслав ту саму дію ще раз, а обробник пройшовся знову.
        await DoAsync(site, back);
        await CheckAsync(site, TimeSpan.FromHours(1));
        Assert.Equal(2, (await ChecksAsync(site.Admin)).Count);
        Assert.Equal(3, site.Gemini.Calls);

        // Кнопка «Порівняти» в репорті бере готову відповідь.
        var report = await CreatedIdAsync(site.Admin, "damage-reports", new
        { toolId = site.Tool, stage = "card", severity = "partial", description = "перевірити" });
        var done = (await ChecksAsync(site.Admin)).Single(c => c.Action == "return");
        var compared = await site.Admin.PostAsJsonAsync($"damage-reports/{report}/comparisons",
            new ComparePhotosDto(done.PreviousSessionId!.Value, done.PhotoSessionId));
        Assert.Equal(HttpStatusCode.OK, compared.StatusCode);
        Assert.Equal(3, site.Gemini.Calls);

        // Ті самі знімки в іншій дії: відповідь уже є.
        var other = await ToolAsync(site.Admin);
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolTake, photo: before, tool: other));
        await DoAsync(site, await ActionAsync(site, SyncActionTypes.ToolReturn, photo: after, tool: other));
        await CheckAsync(site);
        Assert.Equal(4, (await ChecksAsync(site.Admin)).Count);
        Assert.Equal(3, site.Gemini.Calls);
    }
}
