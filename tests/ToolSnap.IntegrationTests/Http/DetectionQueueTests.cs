using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.Controllers;
using Api.DTOs;
using Application.Common.Interfaces;
using Application.Common.Settings;
using Domain.Models.Detection;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using ToolSnap.Detection;
using ToolSnap.Detection.Models;
using Xunit;
using DetectionProgram = ToolSnap.Detection.Worker.Program;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Крок 5: черга розпізнавання, денний ліміт, ізоляція компаній, повтори й кеш.</summary>
[Collection(ApiCollection.Name)]
public class DetectionQueueTests(ApiFactory factory)
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>Підмінений Gemini: відповідає за сценарієм і рахує виклики.</summary>
    private sealed class ScriptedGemini : HttpMessageHandler
    {
        private int _calls;
        private int _inFlight;
        private int _maxInFlight;
        public int Calls => _calls;
        public int InFlight => _inFlight;
        /// <summary>Найбільше одночасних запитів за весь час.</summary>
        public int MaxInFlight => _maxInFlight;
        public Queue<Func<HttpResponseMessage>> Script { get; } = new();
        public TimeSpan Delay { get; set; }

        /// <summary>Затримка окремого виклику (номер від 1): напр., чекати, поки тест відпустить.</summary>
        public Func<int, CancellationToken, Task>? Hold { get; set; }

        /// <summary>Відповідь за номером виклику (замість <see cref="Script"/>).</summary>
        public Func<int, HttpResponseMessage>? Respond { get; set; }

        public static HttpResponseMessage Ok(string toolType = "Дриль") => new(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                candidates = new[]
                {
                    new
                    {
                        content = new
                        {
                            parts = new[]
                            {
                                new { text = $$"""{"detections":[{"toolType":"{{toolType}}","brand":null,"model":null,"confidence":0.9,"redFlagged":false}]}""" }
                            }
                        }
                    }
                }
            }), Encoding.UTF8, "application/json")
        };

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var call = Interlocked.Increment(ref _calls);
            var inFlight = Interlocked.Increment(ref _inFlight);
            lock (Script)
                _maxInFlight = Math.Max(_maxInFlight, inFlight);
            try
            {
                if (Hold is not null)
                    await Hold(call, cancellationToken);
                if (Delay > TimeSpan.Zero)
                    await Task.Delay(Delay, cancellationToken);
                if (Respond is not null)
                    return Respond(call);
                Func<HttpResponseMessage>? next;
                lock (Script)
                    next = Script.Count > 0 ? Script.Dequeue() : null;
                return (next ?? (() => Ok()))();
            }
            finally
            {
                Interlocked.Decrement(ref _inFlight);
            }
        }
    }

    private sealed record Host(WebApplicationFactory<Program> App, ScriptedGemini Gemini) : IAsyncDisposable
    {
        public HttpClient Client(string token)
        {
            var client = App.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        public DetectionJobProcessor Processor(int concurrency = 2, int perCompany = 2, int leaseMinutes = 3) => new(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            // Сторож скасування (heartbeat) — щосекунди, щоб тести не чекали типових 5 с.
            new DetectionSettings
            {
                MaxConcurrency = concurrency,
                MaxConcurrencyPerCompany = perCompany,
                HeartbeatSeconds = 1,
                LeaseMinutes = leaseMinutes
            },
            NullLogger<DetectionJobProcessor>.Instance);

        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private async Task<Host> HostAsync(int waitSeconds = 0)
    {
        // Чужі завдання, що лишились у спільній тестовій базі, не повинні потрапити в наш прохід.
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DetectionJobs
                .IgnoreQueryFilters()
                .Where(x => x.Status == DetectionJobStatuses.Queued || x.Status == DetectionJobStatuses.Processing)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, DetectionJobStatuses.Dead));

        var gemini = new ScriptedGemini();
        var app = factory.WithWebHostBuilder(builder =>
        {
            // Кожен хост має власний пул з'єднань, і неактивні з'єднання в ньому живуть ~5 хв.
            // Хостів у цьому класі багато, тож без короткого строку весь набір тестів упирається
            // в max_connections бази («too many clients already»).
            builder.UseSetting("ConnectionStrings:DefaultConnection", ShortLivedPool);
            builder.UseSetting("Detection:WaitSeconds", waitSeconds.ToString());
            builder.ConfigureTestServices(services => services.AddHttpClient<GeminiService>()
                .ConfigurePrimaryHttpMessageHandler(() => gemini));
        });
        return new Host(app, gemini);
    }

    /// <summary>Тестова база з пулом, що швидко закриває неактивні з'єднання.</summary>
    private static string ShortLivedPool => new Npgsql.NpgsqlConnectionStringBuilder(TestDatabase.ConnectionString)
    {
        ConnectionIdleLifetime = 2,
        ConnectionPruningInterval = 1
    }.ConnectionString;

    private static async Task<Guid> SessionWithPhotoAsync(HttpClient client)
    {
        var actions = await (await client.GetAsync("action-types")).ReadAsync<List<ActionTypeDto>>();
        var session = await (await client.PostAsJsonAsync("photo-sessions",
            new CreatePhotoSessionDto(50.45, 30.52, actions.First().Id))).ReadAsync<PhotoSessionDto>();

        var file = new ByteArrayContent(Png);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse("image/png");
        var form = new MultipartFormDataContent
        {
            { new StringContent(session.Id.ToString()), "PhotoSessionId" },
            { file, "File", "a.png" }
        };
        (await client.PostAsync("photos-for-detection", form)).EnsureSuccessStatusCode();
        return session.Id;
    }

    private static async Task<Guid> JobIdAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("jobId").GetGuid();
    }

    [Fact]
    public async Task A_repeated_post_returns_the_same_job_and_gemini_is_called_once()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);

        var first = await client.PostAsync($"photos-for-detection/detect/{session}", null);
        var second = await client.PostAsync($"photos-for-detection/detect/{session}", null);
        await host.Processor().RunOnceAsync(CancellationToken.None);
        var third = await client.PostAsync($"photos-for-detection/detect/{session}", null);

        var firstJob = await JobIdAsync(first);
        Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
        Assert.Equal(firstJob, await JobIdAsync(second));
        // Готовий результат — у старому форматі (detections + detection) і без нового виклику.
        Assert.Equal(HttpStatusCode.OK, third.StatusCode);
        var body = await third.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Дриль", body.GetProperty("detections")[0].GetProperty("toolType").GetString());
        Assert.Contains("detections", body.GetProperty("detection").GetString());
        Assert.Equal(firstJob, body.GetProperty("jobId").GetGuid());
        Assert.Equal(1, host.Gemini.Calls);
    }

    [Fact]
    public async Task Post_waits_for_the_result_when_it_comes_in_time()
    {
        await using var host = await HostAsync(waitSeconds: 15);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);

        using var stop = new CancellationTokenSource();
        var worker = Task.Run(async () =>
        {
            while (!stop.IsCancellationRequested)
            {
                await host.Processor().RunOnceAsync(CancellationToken.None);
                await Task.Delay(200);
            }
        });
        var response = await client.PostAsync($"photos-for-detection/detect/{session}", null);
        await stop.CancelAsync();
        await worker;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var job = await JobIdAsync(response);
        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        Assert.Equal("succeeded", status.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Someone_elses_job_is_404_and_the_first_read_marks_the_result_seen()
    {
        await using var host = await HostAsync();
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        var (_, workerClient) = await a.AddUserAsync("worker");
        var owner = host.Client(a.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(owner);
        var job = await JobIdAsync(await owner.PostAsync($"photos-for-detection/detect/{session}", null));
        await host.Processor().RunOnceAsync(CancellationToken.None);

        var otherCompany = await host.Client(b.Owner.AccessToken).GetAsync($"detection-jobs/{job}");
        var otherWorker = await workerClient.GetAsync($"detection-jobs/{job}");
        var unseen = await SeenAtAsync(job);
        var own = await owner.GetAsync($"detection-jobs/{job}");

        Assert.Equal(HttpStatusCode.NotFound, otherCompany.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, otherWorker.StatusCode);
        Assert.Null(unseen);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.NotNull(await SeenAtAsync(job));
    }

    private async Task<DateTime?> SeenAtAsync(Guid job)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DetectionJobs
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == job)).ResultSeenAt;
    }

    [Fact]
    public async Task Server_errors_are_retried_and_then_the_job_is_dead()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));
        for (var i = 0; i < DetectionJob.MaxAttempts; i++)
            host.Gemini.Script.Enqueue(() => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));

        var clock = DateTime.UtcNow;
        var states = new List<string>();
        for (var i = 0; i < DetectionJob.MaxAttempts; i++)
        {
            await host.Processor().RunOnceAsync(CancellationToken.None, clock);
            var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
            states.Add(status.GetProperty("status").GetString()!);
            clock = clock.AddMinutes(5);
        }

        Assert.Equal(["queued", "queued", "queued", "dead"], states);
        Assert.Equal(DetectionJob.MaxAttempts, host.Gemini.Calls);
    }

    [Fact]
    public async Task Rate_limit_from_gemini_is_retried_after_retry_after()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));
        host.Gemini.Script.Enqueue(() =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            response.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromSeconds(40));
            return response;
        });
        var clock = DateTime.UtcNow;

        await host.Processor().RunOnceAsync(CancellationToken.None, clock);
        var tooEarly = await host.Processor().RunOnceAsync(CancellationToken.None, clock.AddSeconds(30));
        var onTime = await host.Processor().RunOnceAsync(CancellationToken.None, clock.AddSeconds(41));

        Assert.Equal(0, tooEarly);
        Assert.Equal(1, onTime);
        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        Assert.Equal("succeeded", status.GetProperty("status").GetString());
        Assert.Equal(2, host.Gemini.Calls);
    }

    /// <summary>Скасування без мережі дійшло вже після розпізнавання.</summary>
    [Fact]
    public async Task A_late_cancel_stops_the_ready_push_and_shows_the_job_as_cancelled()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));
        await host.Processor().RunOnceAsync(CancellationToken.None);

        var cancel = await (await client.PatchAsync($"detection-jobs/{job}/cancel", null)).ReadAsync<JsonElement>();

        Assert.True(cancel.GetProperty("cancelled").GetBoolean());
        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        Assert.Equal("cancelled", status.GetProperty("status").GetString());
        using var scope = factory.Services.CreateScope();
        var item = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().SingleAsync(x => x.DedupKey == $"detection:{job}");
        Assert.Equal("skipped", item.Status);
    }

    [Fact]
    public async Task The_same_photos_again_come_from_the_cache_without_calling_gemini()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var first = await SessionWithPhotoAsync(client);
        var second = await SessionWithPhotoAsync(client);

        await client.PostAsync($"photos-for-detection/detect/{first}", null);
        await host.Processor().RunOnceAsync(CancellationToken.None);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{second}", null));
        await host.Processor().RunOnceAsync(CancellationToken.None);

        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        Assert.Equal("succeeded", status.GetProperty("status").GetString());
        Assert.Equal(1, host.Gemini.Calls);
    }

    [Fact]
    public async Task Two_processors_never_take_the_same_job()
    {
        await using var host = await HostAsync();
        host.Gemini.Delay = TimeSpan.FromMilliseconds(300);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        for (var i = 0; i < 3; i++)
        {
            var session = await SessionWithPhotoAsync(client);
            // Різні фото не потрібні: кеш спрацював би лише після завершення першого.
            await client.PostAsync($"photos-for-detection/detect/{session}", null);
        }

        // Усі три завдання однієї компанії: ліміт компанії не має їх обмежити (тест про інше).
        var taken = await Task.WhenAll(
            host.Processor(concurrency: 3, perCompany: 3).RunOnceAsync(CancellationToken.None),
            host.Processor(concurrency: 3, perCompany: 3).RunOnceAsync(CancellationToken.None));

        Assert.Equal(3, taken.Sum());
    }

    [Fact]
    public async Task Prompt_of_company_a_has_no_brands_of_company_b()
    {
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        // Назви брендів зберігаються в нижньому регістрі.
        var onlyB = $"brandofb{Guid.NewGuid():N}"[..20];
        (await b.Client.PostAsJsonAsync("brands", new CreateBrandDto(onlyB))).EnsureSuccessStatusCode();

        async Task<string> PromptAsync(Guid companyId)
        {
            using var scope = factory.Services.CreateScope();
            scope.ServiceProvider.GetRequiredService<ITenantControl>().UseCompany(companyId);
            return await scope.ServiceProvider.GetRequiredService<DetectionPromptBuilder>()
                .BuildDetectionPromptAsync(CancellationToken.None);
        }

        Assert.DoesNotContain(onlyB, await PromptAsync(a.Owner.CompanyId));
        Assert.Contains(onlyB, await PromptAsync(b.Owner.CompanyId));
    }

    [Fact]
    public async Task Parallel_requests_do_not_pass_the_daily_limit()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        (await dev.PutAsJsonAsync($"system/detection-limit/companies/{company.Owner.CompanyId}",
            new DetectionLimitDto(2))).EnsureSuccessStatusCode();
        var sessions = new List<Guid>();
        for (var i = 0; i < 8; i++)
            sessions.Add(await SessionWithPhotoAsync(client));

        var answers = await Task.WhenAll(sessions.Select(s =>
            client.PostAsync($"photos-for-detection/detect/{s}?wait=0", null)));

        Assert.Equal(2, answers.Count(r => r.StatusCode == HttpStatusCode.Accepted));
        Assert.Equal(6, answers.Count(r => r.StatusCode == HttpStatusCode.TooManyRequests));
    }

    [Theory]
    [InlineData("x.txt", new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 }, "image/jpeg")]
    [InlineData("x.jpg", new byte[] { 0x89, 0x50, 0x4E, 0x47 }, "image/png")]
    public void The_type_for_the_model_comes_from_the_content(string name, byte[] content, string type) =>
        Assert.Equal(type, GeminiService.GetMimeType(name, content));

    [Fact]
    public async Task Daily_limit_blocks_new_jobs_and_a_company_value_beats_the_system_one()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        var system = await (await dev.GetAsync("system/detection-limit")).ReadAsync<DetectionLimitDto>();

        (await dev.PutAsJsonAsync($"system/detection-limit/companies/{company.Owner.CompanyId}",
            new DetectionLimitDto(2))).EnsureSuccessStatusCode();
        var sessions = new List<Guid>();
        for (var i = 0; i < 3; i++)
            sessions.Add(await SessionWithPhotoAsync(client));

        var r1 = await client.PostAsync($"photos-for-detection/detect/{sessions[0]}", null);
        var r2 = await client.PostAsync($"photos-for-detection/detect/{sessions[1]}", null);
        var r3 = await client.PostAsync($"photos-for-detection/detect/{sessions[2]}", null);
        // Повтор для вже створеного завдання ліміт не витрачає.
        var again = await client.PostAsync($"photos-for-detection/detect/{sessions[0]}", null);

        Assert.True(system.DailyLimit > 2);
        Assert.Equal(HttpStatusCode.Accepted, r1.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, r2.StatusCode);
        Assert.Equal((HttpStatusCode)429, r3.StatusCode);
        Assert.Contains("Оберіть інструмент вручну", await r3.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Accepted, again.StatusCode);

        // Окреме значення прибрано — діє системне.
        (await dev.DeleteAsync($"system/detection-limit/companies/{company.Owner.CompanyId}")).EnsureSuccessStatusCode();
        var afterReset = await client.PostAsync($"photos-for-detection/detect/{sessions[2]}", null);
        Assert.Equal(HttpStatusCode.Accepted, afterReset.StatusCode);
    }

    [Fact]
    public async Task Cancelled_before_processing_does_not_use_the_limit_but_cancelled_during_does()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        (await dev.PutAsJsonAsync($"system/detection-limit/companies/{company.Owner.CompanyId}",
            new DetectionLimitDto(1))).EnsureSuccessStatusCode();
        async Task<HttpResponseMessage> DetectAsync() =>
            await client.PostAsync($"photos-for-detection/detect/{await SessionWithPhotoAsync(client)}", null);

        // Ще в черзі: ШІ не викликали, місце в ліміті звільняється.
        var queued = await JobIdAsync(await DetectAsync());
        (await client.PatchAsync($"detection-jobs/{queued}/cancel", null)).EnsureSuccessStatusCode();
        var second = await DetectAsync();
        Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);

        // Обробка вже почалася, а результат скасували: виклик зроблено, місце зайняте.
        await host.Processor().RunOnceAsync(CancellationToken.None);
        (await client.PatchAsync($"detection-jobs/{await JobIdAsync(second)}/cancel", null)).EnsureSuccessStatusCode();
        Assert.Equal((HttpStatusCode)429, (await DetectAsync()).StatusCode);
    }

    [Fact]
    public async Task Deleting_the_photos_does_not_give_the_calls_back()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);
        (await dev.PutAsJsonAsync($"system/detection-limit/companies/{company.Owner.CompanyId}",
            new DetectionLimitDto(2))).EnsureSuccessStatusCode();

        var sessions = new List<Guid>();
        for (var i = 0; i < 2; i++)
        {
            sessions.Add(await SessionWithPhotoAsync(client));
            var started = await client.PostAsync($"photos-for-detection/detect/{sessions[i]}", null);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        }

        await host.Processor().RunOnceAsync(CancellationToken.None);
        foreach (var photo in await (await client.GetAsync("photos-for-detection")).ReadAsync<List<PhotoForDetectionDto>>())
            (await client.DeleteAsync($"photos-for-detection/{photo.Id}")).EnsureSuccessStatusCode();
        foreach (var session in sessions)
            (await client.DeleteAsync($"photo-sessions/{session}")).EnsureSuccessStatusCode();

        var again = await client.PostAsync($"photos-for-detection/detect/{await SessionWithPhotoAsync(client)}", null);
        Assert.Equal((HttpStatusCode)429, again.StatusCode);
    }

    [Fact]
    public async Task Appdeveloper_changes_limits_but_sees_no_company_data()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        var list = await (await dev.GetAsync("system/detection-limit/companies"))
            .ReadAsync<List<CompanyDetectionLimitDto>>();
        // Дані компаній — лише для їхніх адміністраторів.
        var assignments = await dev.GetAsync("tool-assignments");
        var overdue = await dev.GetAsync("overdue-report");
        var byOwner = await company.Client.GetAsync("system/detection-limit");
        var negative = await dev.PutAsJsonAsync("system/detection-limit", new DetectionLimitDto(-1));

        Assert.Contains(list, c => c.CompanyId == company.Owner.CompanyId && c.Name.StartsWith("co-"));
        Assert.Equal(HttpStatusCode.Forbidden, assignments.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, overdue.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, byOwner.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, negative.StatusCode);
    }

    [Fact]
    public async Task Detection_after_the_subscription_is_restricted_is_402()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Subscription:Enforce", "true"));
        var company = await TestCompany.RegisterAsync(factory);
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", company.Owner.AccessToken);
        // Сесію знято, поки обмеження не діяло; нова компанія без оплати з Enforce=true — обмежена.
        var session = await SessionWithPhotoAsync(company.Client);

        var response = await client.PostAsync($"photos-for-detection/detect/{session}", null);

        Assert.Equal(HttpStatusCode.PaymentRequired, response.StatusCode);
    }

    // ---- крок 7: push «результат готовий» ------------------------------------------------

    private sealed class CountingPush : Application.Common.Interfaces.Services.INotificationService
    {
        public List<Application.Common.Interfaces.Services.PushMessage> Sent { get; } = [];

        public Task<Application.Common.Interfaces.Services.PushOutcome> SendPushAsync(string deviceId,
            Application.Common.Interfaces.Services.PushMessage message, CancellationToken cancellationToken)
        {
            lock (Sent) Sent.Add(message);
            return Task.FromResult(Application.Common.Interfaces.Services.PushOutcome.Delivered);
        }
    }

    private async Task<List<Domain.Models.Notifications.NotificationOutboxItem>> ReadyItemsAsync(Guid job)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
            .AsNoTracking().Where(x => x.DedupKey == DetectionJobProcessor.ReadyDedupKey(job)).ToListAsync();
    }

    private async Task<(Host Host, HttpClient Client, Guid Job, CountingPush Push,
        Infrastructure.BackgroundJobs.NotificationDispatcherJob Dispatcher)> FinishedJobAsync()
    {
        var (host, client, jobs, push, dispatcher) = await FinishedJobsAsync(1, TimeSpan.Zero);
        return (host, client, jobs[0], push, dispatcher);
    }

    /// <summary>Кілька завершених завдань одного власника (з пристроєм для push); Gemini відповідає
    /// із затримкою <paramref name="geminiDelay"/>, усі завдання обробляються одночасно.</summary>
    private async Task<(Host Host, HttpClient Client, Guid[] Jobs, CountingPush Push,
        Infrastructure.BackgroundJobs.NotificationDispatcherJob Dispatcher)> FinishedJobsAsync(int count, TimeSpan geminiDelay,
        Func<Host, TestCompany, Task<(HttpClient Client, Guid UserId)>>? jobOwner = null)
    {
        var host = await HostAsync();
        host.Gemini.Delay = geminiDelay;
        var push = new CountingPush();
        var company = await TestCompany.RegisterAsync(factory);
        // Типово завдання створює власник компанії; [jobOwner] — інший користувач.
        var (client, userId) = jobOwner is null
            ? (host.Client(company.Owner.AccessToken), company.Owner.Id)
            : await jobOwner(host, company);
        (await client.PatchAsJsonAsync($"users/{userId}/fcm-token",
            new SetUserFcmTokenDto($"fid-{Guid.NewGuid():N}"))).EnsureSuccessStatusCode();
        var jobs = new Guid[count];
        for (var i = 0; i < count; i++)
        {
            var session = await SessionWithPhotoAsync(client);
            jobs[i] = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));
        }
        await host.Processor(concurrency: Math.Max(2, count)).RunOnceAsync(CancellationToken.None);

        // Інші записи черги не повинні заступати наші (диспетчер бере по 50).
        var keys = jobs.Select(DetectionJobProcessor.ReadyDedupKey).ToList();
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().NotificationOutbox
                .Where(x => x.Status == Domain.Models.Notifications.OutboxStatuses.Pending
                            && !keys.Contains(x.DedupKey))
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, Domain.Models.Notifications.OutboxStatuses.Skipped));

        var pushHost = host.App.WithWebHostBuilder(b => b.ConfigureTestServices(
            services => services.AddScoped<Application.Common.Interfaces.Services.INotificationService>(_ => push)));
        var dispatcher = new Infrastructure.BackgroundJobs.NotificationDispatcherJob(
            pushHost.Services.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<Infrastructure.BackgroundJobs.NotificationDispatcherJob>.Instance);
        return (host, client, jobs, push, dispatcher);
    }

    [Fact]
    public async Task A_finished_unseen_result_is_queued_for_push_with_a_delay_and_a_route()
    {
        var (host, _, job, push, dispatcher) = await FinishedJobAsync();
        await using var _host = host;

        var item = Assert.Single(await ReadyItemsAsync(job));
        var early = await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow);
        var onTime = await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow.AddSeconds(15));

        Assert.Equal(Domain.Models.Notifications.OutboxKinds.DetectionReady, item.Kind);
        Assert.Equal($"/detection/{job}", item.Route);
        Assert.True(item.NextAttemptAt >= item.CreatedAt.AddSeconds(9));
        Assert.Equal(0, early);
        Assert.Equal(1, onTime);
        Assert.Equal($"/detection/{job}", Assert.Single(push.Sent).Route);
    }

    [Fact]
    public async Task No_push_when_the_result_was_already_taken_by_polling()
    {
        var (host, client, job, push, dispatcher) = await FinishedJobAsync();
        await using var _host = host;

        (await client.GetAsync($"detection-jobs/{job}")).EnsureSuccessStatusCode();
        await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow.AddSeconds(15));

        Assert.Empty(push.Sent);
        Assert.Equal(Domain.Models.Notifications.OutboxStatuses.Skipped, Assert.Single(await ReadyItemsAsync(job)).Status);
    }

    [Fact]
    public async Task An_admin_opening_the_result_first_does_not_take_the_workers_push()
    {
        HttpClient? admin = null;
        var (host, _, jobs, push, dispatcher) = await FinishedJobsAsync(1, TimeSpan.Zero, async (h, company) =>
        {
            admin = h.Client(company.Owner.AccessToken);
            var (worker, workerClient) = await company.AddUserAsync("worker");
            return (h.Client(workerClient.DefaultRequestHeaders.Authorization!.Parameter!), worker.Id);
        });
        await using var _host = host;
        var job = jobs[0];
        var session = (await JobRowAsync(job)).PhotoSessionId.Value;

        // Адміністратор дивиться результат обома шляхами: за статусом і повторним POST.
        (await admin!.GetAsync($"detection-jobs/{job}")).EnsureSuccessStatusCode();
        (await admin.PostAsync($"photos-for-detection/detect/{session}", null)).EnsureSuccessStatusCode();
        var seen = await SeenAtAsync(job);
        await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow.AddSeconds(15));
        await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow.AddMinutes(5));

        Assert.Null(seen);
        Assert.Equal($"/detection/{job}", Assert.Single(push.Sent).Route);
        Assert.Equal(Domain.Models.Notifications.OutboxStatuses.Sent, Assert.Single(await ReadyItemsAsync(job)).Status);
    }

    private async Task<DetectionJob> JobRowAsync(Guid job)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DetectionJobs
            .IgnoreQueryFilters().AsNoTracking().SingleAsync(x => x.Id == job);
    }

    [Fact]
    public async Task A_slow_result_is_pushed_only_after_the_delay_from_the_real_finish()
    {
        // Gemini відповідає довше за затримку push: раніше затримка рахувалась від захоплення
        // завдання, і push був «на часі» одразу після збереження.
        var geminiDelay = DetectionJobProcessor.ReadyPushDelay + TimeSpan.FromSeconds(1);
        var claimed = DateTime.UtcNow;
        var (host, client, jobs, push, dispatcher) = await FinishedJobsAsync(2, geminiDelay);
        await using var _host = host;
        var processed = DateTime.UtcNow;
        var polled = await JobRowAsync(jobs[0]);
        var left = await JobRowAsync(jobs[1]);

        foreach (var row in new[] { polled, left })
        {
            // finished_at — після відповіді Gemini, а не мить захоплення.
            Assert.True(row.FinishedAt >= row.CreatedAt);
            Assert.True(row.FinishedAt >= claimed + geminiDelay - TimeSpan.FromMilliseconds(100));
            Assert.True(row.FinishedAt <= processed);
            var item = Assert.Single(await ReadyItemsAsync(row.Id));
            Assert.True((item.NextAttemptAt - (row.FinishedAt!.Value + DetectionJobProcessor.ReadyPushDelay)).Duration()
                        < TimeSpan.FromMilliseconds(1));
        }

        // Ще до кінця затримки від завершення — нічого; користувач на екрані забирає перший результат.
        var early = await dispatcher.RunAsync(CancellationToken.None,
            left.FinishedAt!.Value + DetectionJobProcessor.ReadyPushDelay - TimeSpan.FromSeconds(1));
        (await client.GetAsync($"detection-jobs/{jobs[0]}")).EnsureSuccessStatusCode();
        var onTime = await dispatcher.RunAsync(CancellationToken.None,
            left.FinishedAt!.Value + DetectionJobProcessor.ReadyPushDelay + TimeSpan.FromSeconds(1));

        Assert.Equal(0, early);
        Assert.Equal(1, onTime);
        Assert.Equal($"/detection/{jobs[1]}", Assert.Single(push.Sent).Route);
        Assert.Equal(Domain.Models.Notifications.OutboxStatuses.Skipped, Assert.Single(await ReadyItemsAsync(jobs[0])).Status);
    }

    [Fact]
    public async Task Finishing_the_same_job_again_does_not_queue_a_second_push()
    {
        var (host, _, job, _, _) = await FinishedJobAsync();
        await using var _host = host;
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DetectionJobs
                .IgnoreQueryFilters().Where(x => x.Id == job)
                .ExecuteUpdateAsync(u => u.SetProperty(x => x.Status, DetectionJobStatuses.Queued));

        await host.Processor().RunOnceAsync(CancellationToken.None);

        Assert.Single(await ReadyItemsAsync(job));
    }

    [Fact]
    public async Task Appdeveloper_can_open_the_panel_but_a_worker_still_cannot()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = (await company.AddUserAsync("worker")).User;

        var dev = await factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(ApiFactory.AppDeveloperEmail, TestCompany.Password, "admin"));
        var workerLogin = await factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password, "admin"));

        Assert.Equal(HttpStatusCode.OK, dev.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, workerLogin.StatusCode);
    }

    [Fact]
    public async Task A_short_wait_from_the_new_app_returns_202_quickly()
    {
        await using var host = await HostAsync(waitSeconds: 30);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var started = DateTime.UtcNow;

        // Обробника немає: без ?wait запит чекав би 30 с.
        var response = await client.PostAsync($"photos-for-detection/detect/{session}?wait=1", null);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        Assert.True(DateTime.UtcNow - started < TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task With_subscriptions_enforced_appdeveloper_still_opens_the_panel_and_changes_the_limit()
    {
        await using var app = factory.WithWebHostBuilder(b => b.UseSetting("Subscription:Enforce", "true"));

        var login = await app.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(ApiFactory.AppDeveloperEmail, TestCompany.Password, "admin"));
        var auth = await login.ReadAsync<AuthenticationResponseDto>();
        var dev = app.CreateClient();
        dev.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        var current = await (await dev.GetAsync("system/detection-limit")).ReadAsync<DetectionLimitDto>();
        var put = await dev.PutAsJsonAsync("system/detection-limit", current);

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        Assert.Equal(HttpStatusCode.OK, put.StatusCode);
    }

    // ---- скасування ---------------------------------------------------------------------

    private static async Task<JsonElement> CancelAsync(HttpClient client, Guid job, HttpStatusCode expected = HttpStatusCode.OK)
    {
        var response = await client.PatchAsync($"detection-jobs/{job}/cancel", null);
        Assert.Equal(expected, response.StatusCode);
        return expected == HttpStatusCode.OK ? await response.Content.ReadFromJsonAsync<JsonElement>() : default;
    }

    [Fact]
    public async Task A_cancelled_job_is_not_processed_and_repeating_the_cancel_is_harmless()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));

        var first = await CancelAsync(client, job);
        var again = await CancelAsync(client, job);
        await host.Processor().RunOnceAsync(CancellationToken.None);
        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        var retry = await client.PostAsync($"photos-for-detection/detect/{session}", null);

        Assert.Equal("cancelled", first.GetProperty("status").GetString());
        Assert.True(first.GetProperty("cancelled").GetBoolean());
        Assert.False(again.GetProperty("cancelled").GetBoolean());
        Assert.Equal("cancelled", status.GetProperty("status").GetString());
        Assert.Equal(0, host.Gemini.Calls);
        Assert.Empty(await ReadyItemsAsync(job));
        Assert.Equal(HttpStatusCode.Conflict, retry.StatusCode);
    }

    [Fact]
    public async Task Cancelling_a_job_whose_result_was_seen_keeps_it()
    {
        await using var host = await HostAsync();
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));
        await host.Processor().RunOnceAsync(CancellationToken.None);
        // Власник уже забрав результат — скасовувати нічого.
        (await client.GetAsync($"detection-jobs/{job}")).EnsureSuccessStatusCode();

        var cancel = await CancelAsync(client, job);
        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();

        Assert.False(cancel.GetProperty("cancelled").GetBoolean());
        Assert.Equal("succeeded", status.GetProperty("status").GetString());
        Assert.Equal("Дриль", status.GetProperty("detections")[0].GetProperty("toolType").GetString());
    }

    [Fact]
    public async Task Only_the_owner_can_cancel_someone_elses_job_is_404()
    {
        await using var host = await HostAsync();
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await a.AddUserAsync("worker");
        var owner = host.Client(a.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(owner);
        var job = await JobIdAsync(await owner.PostAsync($"photos-for-detection/detect/{session}", null));

        await CancelAsync(host.Client(b.Owner.AccessToken), job, HttpStatusCode.NotFound);
        await CancelAsync(worker, job, HttpStatusCode.NotFound);
        await CancelAsync(owner, Guid.NewGuid(), HttpStatusCode.NotFound);
        var status = await (await owner.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();

        Assert.Equal("queued", status.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Cancelling_after_the_result_is_ready_cancels_the_queued_push()
    {
        var (host, client, job, push, dispatcher) = await FinishedJobAsync();
        await using var _host = host;
        Assert.Equal(Domain.Models.Notifications.OutboxStatuses.Pending, Assert.Single(await ReadyItemsAsync(job)).Status);

        await CancelAsync(client, job);
        await dispatcher.RunAsync(CancellationToken.None, DateTime.UtcNow.AddSeconds(15));

        Assert.Empty(push.Sent);
        Assert.Equal(Domain.Models.Notifications.OutboxStatuses.Skipped, Assert.Single(await ReadyItemsAsync(job)).Status);
    }

    [Fact]
    public async Task Cancelling_while_gemini_works_discards_the_result_and_queues_no_push()
    {
        await using var host = await HostAsync();
        host.Gemini.Delay = TimeSpan.FromMilliseconds(1500);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));

        var processing = host.Processor().RunOnceAsync(CancellationToken.None);
        // Чекаємо, поки Gemini почне «думати».
        for (var i = 0; i < 50 && host.Gemini.Calls == 0; i++)
            await Task.Delay(50);
        await CancelAsync(client, job);
        await processing;

        var status = await (await client.GetAsync($"detection-jobs/{job}")).ReadAsync<JsonElement>();
        Assert.Equal(1, host.Gemini.Calls);
        Assert.Equal("cancelled", status.GetProperty("status").GetString());
        Assert.Empty(await ReadyItemsAsync(job));
    }

    [Fact]
    public async Task Cancelling_while_gemini_hangs_interrupts_the_request_quickly()
    {
        await using var host = await HostAsync();
        // Gemini «висить» довше за будь-який таймаут тесту; перервати може лише скасування.
        host.Gemini.Delay = TimeSpan.FromMinutes(10);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));

        var processing = host.Processor().RunOnceAsync(CancellationToken.None);
        for (var i = 0; i < 100 && host.Gemini.Calls == 0; i++)
            await Task.Delay(50);
        var cancelledAt = DateTime.UtcNow;
        await CancelAsync(client, job);
        var finishedInTime = await Task.WhenAny(processing, Task.Delay(TimeSpan.FromSeconds(10))) == processing;
        var interruptedAfter = DateTime.UtcNow - cancelledAt;
        await processing;

        var row = await JobRowAsync(job);
        Assert.True(finishedInTime);
        // Сторож перевіряє щосекунди: перервано за кілька секунд, а не через 10 хв.
        Assert.True(interruptedAfter < TimeSpan.FromSeconds(5));
        Assert.Equal(1, host.Gemini.Calls);
        Assert.Equal(DetectionJobStatuses.Cancelled, row.Status);
        Assert.Null(row.Result);
        Assert.Null(row.Error);
        // Перерване скасуванням — не збій моделі: спроба не повторюється.
        Assert.Equal(1, row.Attempts);
        Assert.Empty(await ReadyItemsAsync(job));
    }

    [Fact]
    public async Task Stopping_the_service_interrupts_gemini_and_returns_the_job_to_the_queue()
    {
        await using var host = await HostAsync();
        host.Gemini.Delay = TimeSpan.FromMinutes(10);
        var company = await TestCompany.RegisterAsync(factory);
        var client = host.Client(company.Owner.AccessToken);
        var session = await SessionWithPhotoAsync(client);
        var job = await JobIdAsync(await client.PostAsync($"photos-for-detection/detect/{session}", null));

        using var stopping = new CancellationTokenSource();
        var processing = host.Processor().RunOnceAsync(stopping.Token);
        for (var i = 0; i < 100 && host.Gemini.Calls == 0; i++)
            await Task.Delay(50);
        await stopping.CancelAsync();
        var finishedInTime = await Task.WhenAny(processing, Task.Delay(TimeSpan.FromSeconds(10))) == processing;
        await processing;
        var released = await JobRowAsync(job);

        // Після перезапуску завдання береться знову й завершується.
        host.Gemini.Delay = TimeSpan.Zero;
        var taken = await host.Processor().RunOnceAsync(CancellationToken.None);
        var done = await JobRowAsync(job);

        Assert.True(finishedInTime);
        Assert.Equal(DetectionJobStatuses.Queued, released.Status);
        Assert.Null(released.LockedUntil);
        Assert.Equal(0, released.Attempts);
        Assert.Equal(1, taken);
        Assert.Equal(DetectionJobStatuses.Succeeded, done.Status);
        Assert.Equal(1, done.Attempts);
        Assert.Equal(2, host.Gemini.Calls);
    }

    // ---- одночасна обробка (проблема 3) -----------------------------------------------------

    private static async Task<Guid> NewJobAsync(HttpClient client)
        => await JobIdAsync(await client.PostAsync(
            $"photos-for-detection/detect/{await SessionWithPhotoAsync(client)}", null));

    private static async Task<bool> EventuallyAsync(Func<Task<bool>> condition, int seconds = 15)
    {
        var until = DateTime.UtcNow.AddSeconds(seconds);
        while (DateTime.UtcNow < until)
        {
            if (await condition())
                return true;
            await Task.Delay(100);
        }
        return await condition();
    }

    private async Task<Dictionary<string, int>> StatusesAsync(Guid companyId)
    {
        using var scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().DetectionJobs
            .IgnoreQueryFilters().AsNoTracking().Where(x => x.CompanyId == companyId)
            .GroupBy(x => x.Status).ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    private static int Count(Dictionary<string, int> statuses, string status)
        => statuses.TryGetValue(status, out var n) ? n : 0;

    [Fact]
    public async Task A_slow_job_does_not_block_a_fast_one()
    {
        await using var host = await HostAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (call, ct) => call == 1 ? gate.Task.WaitAsync(ct) : Task.CompletedTask;
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        var slow = await NewJobAsync(host.Client(a.Owner.AccessToken));
        var processor = host.Processor();
        await processor.StartAsync(CancellationToken.None);
        try
        {
            Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 1)));
            var fast = await NewJobAsync(host.Client(b.Owner.AccessToken));

            Assert.True(await EventuallyAsync(async () =>
                (await JobRowAsync(fast)).Status == DetectionJobStatuses.Succeeded));
            Assert.Equal(DetectionJobStatuses.Processing, (await JobRowAsync(slow)).Status);

            gate.SetResult();
            Assert.True(await EventuallyAsync(async () =>
                (await JobRowAsync(slow)).Status == DetectionJobStatuses.Succeeded));
        }
        finally
        {
            gate.TrySetResult();
            await processor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task No_more_than_max_concurrency_jobs_run_at_once()
    {
        await using var host = await HostAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (_, ct) => gate.Task.WaitAsync(ct);
        var a = await TestCompany.RegisterAsync(factory);
        var b = await TestCompany.RegisterAsync(factory);
        var jobs = new List<Guid>();
        for (var i = 0; i < 3; i++)
            jobs.Add(await NewJobAsync(host.Client(a.Owner.AccessToken)));
        for (var i = 0; i < 2; i++)
            jobs.Add(await NewJobAsync(host.Client(b.Owner.AccessToken)));
        var processor = host.Processor(concurrency: 3, perCompany: 3);
        await processor.StartAsync(CancellationToken.None);
        try
        {
            Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 3)));
            // Кілька проходів черги: четверте завдання не береться, поки зайняті три місця.
            await Task.Delay(2500);
            Assert.Equal(3, host.Gemini.Calls);
            Assert.Equal(3, host.Gemini.InFlight);

            gate.SetResult();
            foreach (var job in jobs)
                Assert.True(await EventuallyAsync(async () =>
                    (await JobRowAsync(job)).Status == DetectionJobStatuses.Succeeded));
            Assert.Equal(3, host.Gemini.MaxInFlight);
        }
        finally
        {
            gate.TrySetResult();
            await processor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task One_company_takes_at_most_its_share_and_another_company_still_gets_a_slot()
    {
        await using var host = await HostAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (_, ct) => gate.Task.WaitAsync(ct);
        var busy = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        var jobs = new List<Guid>();
        for (var i = 0; i < 4; i++)
            jobs.Add(await NewJobAsync(host.Client(busy.Owner.AccessToken)));
        jobs.Add(await NewJobAsync(host.Client(other.Owner.AccessToken)));
        var processor = host.Processor(concurrency: 4, perCompany: 2);
        await processor.StartAsync(CancellationToken.None);
        try
        {
            Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 3)));
            await Task.Delay(2500);
            var busyStatuses = await StatusesAsync(busy.Owner.CompanyId);
            var otherStatuses = await StatusesAsync(other.Owner.CompanyId);

            // Вільне четверте місце є, але третє завдання тієї ж компанії не береться.
            Assert.Equal(3, host.Gemini.Calls);
            Assert.Equal(2, Count(busyStatuses, DetectionJobStatuses.Processing));
            Assert.Equal(2, Count(busyStatuses, DetectionJobStatuses.Queued));
            Assert.Equal(1, Count(otherStatuses, DetectionJobStatuses.Processing));

            gate.SetResult();
            foreach (var job in jobs)
                Assert.True(await EventuallyAsync(async () =>
                    (await JobRowAsync(job)).Status == DetectionJobStatuses.Succeeded));
        }
        finally
        {
            gate.TrySetResult();
            await processor.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task The_company_limit_holds_across_two_processors()
    {
        await using var host = await HostAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (_, ct) => gate.Task.WaitAsync(ct);
        var company = await TestCompany.RegisterAsync(factory);
        for (var i = 0; i < 4; i++)
            await NewJobAsync(host.Client(company.Owner.AccessToken));

        var both = Task.WhenAll(
            host.Processor(concurrency: 4, perCompany: 2).RunOnceAsync(CancellationToken.None),
            host.Processor(concurrency: 4, perCompany: 2).RunOnceAsync(CancellationToken.None));
        await Task.Delay(1500);
        var statuses = await StatusesAsync(company.Owner.CompanyId);
        gate.SetResult();
        var taken = await both;

        Assert.Equal(2, Count(statuses, DetectionJobStatuses.Processing));
        Assert.Equal(2, taken.Sum());
        Assert.Equal(2, host.Gemini.Calls);
    }

    [Fact]
    public async Task Heartbeat_extends_the_lease_of_a_slow_job()
    {
        await using var host = await HostAsync();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (_, ct) => gate.Task.WaitAsync(ct);
        var company = await TestCompany.RegisterAsync(factory);
        var job = await NewJobAsync(host.Client(company.Owner.AccessToken));

        var processing = host.Processor(leaseMinutes: 1).RunOnceAsync(CancellationToken.None);
        Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 1)));
        var first = (await JobRowAsync(job)).LockedUntil;
        await Task.Delay(2500);
        var later = (await JobRowAsync(job)).LockedUntil;
        gate.SetResult();
        await processing;

        Assert.NotNull(first);
        Assert.True(later > first!.Value.AddSeconds(1));
        Assert.Equal(DetectionJobStatuses.Succeeded, (await JobRowAsync(job)).Status);
    }

    [Fact]
    public async Task A_job_taken_over_after_its_lease_expired_is_saved_only_by_the_new_owner()
    {
        await using var host = await HostAsync();
        var first = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Gemini.Hold = (call, ct) => (call == 1 ? first : second).Task.WaitAsync(ct);
        host.Gemini.Respond = call => ScriptedGemini.Ok(call == 1 ? "Перфоратор" : "Дриль");
        var company = await TestCompany.RegisterAsync(factory);
        var job = await NewJobAsync(host.Client(company.Owner.AccessToken));

        var oldOwner = host.Processor(leaseMinutes: 1).RunOnceAsync(CancellationToken.None);
        Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 1)));
        // Інший процес бачить оренду простроченою (його годинник на 2 хв попереду) і перехоплює.
        var newOwner = host.Processor().RunOnceAsync(CancellationToken.None, DateTime.UtcNow.AddMinutes(2));
        Assert.True(await EventuallyAsync(() => Task.FromResult(host.Gemini.Calls == 2)));

        // Старий власник помічає це на heartbeat і перериває свій запит, нічого не зберігши.
        var oldStopped = await Task.WhenAny(oldOwner, Task.Delay(TimeSpan.FromSeconds(5))) == oldOwner;
        first.SetResult();
        await oldOwner;
        var meanwhile = await JobRowAsync(job);
        second.SetResult();
        await newOwner;
        var done = await (await host.Client(company.Owner.AccessToken).GetAsync($"detection-jobs/{job}"))
            .ReadAsync<JsonElement>();

        Assert.True(oldStopped);
        Assert.Equal(DetectionJobStatuses.Processing, meanwhile.Status);
        Assert.Null(meanwhile.Result);
        Assert.Equal(2, meanwhile.Attempts);
        Assert.Equal("succeeded", done.GetProperty("status").GetString());
        Assert.Equal("Дриль", done.GetProperty("detections")[0].GetProperty("toolType").GetString());
        Assert.True((await ReadyItemsAsync(job)).Count <= 1);
    }

    [Fact]
    public void Detection_settings_are_validated()
    {
        Assert.Null(new DetectionSettings().Validate());
        Assert.Equal(4, new DetectionSettings().MaxConcurrency);
        Assert.Equal(2, new DetectionSettings().MaxConcurrencyPerCompany);
        Assert.NotNull(new DetectionSettings { MaxConcurrency = 0 }.Validate());
        Assert.NotNull(new DetectionSettings { MaxConcurrency = 33 }.Validate());
        Assert.NotNull(new DetectionSettings { MaxConcurrencyPerCompany = 0 }.Validate());
        Assert.NotNull(new DetectionSettings { HeartbeatSeconds = 0 }.Validate());
        // Heartbeat має встигати щонайменше двічі за оренду.
        Assert.NotNull(new DetectionSettings { HeartbeatSeconds = 40, LeaseMinutes = 1 }.Validate());
        Assert.NotNull(new DetectionSettings { LeaseMinutes = 0 }.Validate());
        // Ліміт компанії більший за загальний не діє, але й не ламає запуск.
        Assert.Equal(1, new DetectionSettings { MaxConcurrency = 1 }.EffectivePerCompany);
        Assert.Throws<InvalidOperationException>(() => new DetectionJobProcessor(
            factory.Services.GetRequiredService<IServiceScopeFactory>(),
            new DetectionSettings { MaxConcurrency = 0 }, NullLogger<DetectionJobProcessor>.Instance));
    }

    [Fact]
    public async Task The_api_and_the_detection_service_read_the_same_detection_settings()
    {
        void Configure(IWebHostBuilder builder)
        {
            builder.UseSetting("Detection:MaxConcurrency", "6");
            builder.UseSetting("Detection:MaxConcurrencyPerCompany", "3");
            builder.UseSetting("Detection:HeartbeatSeconds", "2");
            builder.UseSetting("GeminiSettings:TimeoutSeconds", "90");
        }

        await using var api = factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:DefaultConnection", ShortLivedPool);
            Configure(builder);
        });
        var workerHasProcessor = false;
        await using var worker = new WebApplicationFactory<DetectionProgram>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:DefaultConnection", ShortLivedPool);
            builder.UseSetting("Encryption:Key", TestDatabase.EncryptionKey);
            builder.UseSetting("GeminiSettings:ApiKey", "test-key");
            Configure(builder);
            builder.ConfigureTestServices(services =>
            {
                workerHasProcessor = services.Any(d => d.ImplementationType == typeof(DetectionJobProcessor));
                // Обробку не запускаємо: вона брала б завдання спільної тестової бази.
                foreach (var hosted in services.Where(d => d.ServiceType == typeof(Microsoft.Extensions.Hosting.IHostedService)).ToList())
                    services.Remove(hosted);
            });
        });

        foreach (var services in new[] { api.Services, worker.Services })
        {
            var settings = services.GetRequiredService<DetectionSettings>();
            Assert.Equal(6, settings.MaxConcurrency);
            Assert.Equal(3, settings.MaxConcurrencyPerCompany);
            Assert.Equal(2, settings.HeartbeatSeconds);
            Assert.Null(settings.Validate());
            var gemini = services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(GeminiService));
            Assert.Equal(TimeSpan.FromSeconds(90), gemini.Timeout);
        }
        Assert.True(workerHasProcessor);
    }

    [Fact]
    public async Task Appdeveloper_sees_only_id_name_and_limit_of_companies()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        var list = await (await dev.GetAsync("system/detection-limit/companies")).ReadAsync<List<JsonElement>>();
        var one = await (await dev.GetAsync($"system/detection-limit/companies/{company.Owner.CompanyId}"))
            .ReadAsync<JsonElement>();

        // Лише ці поля — ні кількості людей чи інструментів, ні адрес, ні контактів.
        string[] allowed = ["companyId", "name", "dailyLimit", "effectiveLimit"];
        foreach (var row in list.Append(one))
            Assert.Equal(allowed, row.EnumerateObject().Select(p => p.Name).ToArray());
        Assert.Contains(list, r => r.GetProperty("companyId").GetGuid() == company.Owner.CompanyId);
    }

    [Theory]
    [InlineData("users")]
    [InlineData("tools")]
    [InlineData("locations")]
    [InlineData("vehicles")]
    [InlineData("fleet-stats")]
    [InlineData("tool-assignments")]
    [InlineData("statistics/company")]
    [InlineData("overdue-report")]
    [InlineData("modules")]
    [InlineData("subscription")]
    [InlineData("photo-sessions")]
    [InlineData("rentals")]
    public async Task Appdeveloper_gets_403_on_company_data(string route)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        var response = await dev.GetAsync(route);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Appdeveloper_keeps_profile_limits_and_shared_dictionaries()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var dev = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        foreach (var route in new[] { "auth/profile", "system/detection-limit", "roles", "tool-statuses", "brands" })
            Assert.Equal(HttpStatusCode.OK, (await dev.GetAsync(route)).StatusCode);
        // Власник компанії під цей фільтр не потрапляє.
        Assert.Equal(HttpStatusCode.OK, (await company.Client.GetAsync("users")).StatusCode);
    }
}
