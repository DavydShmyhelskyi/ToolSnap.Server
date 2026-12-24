using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Вхід у панель за кодом, який підтверджують у телефоні.</summary>
[Collection(ApiCollection.Name)]
public class AdminLoginTests(ApiFactory factory)
{
    private const string Chrome =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/130.0 Safari/537.36";

    private WebApplicationFactory<Program> Host(int? lookupLimit = null, bool enforce = false) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AdminLogin:AllowPassword", "false");
            builder.UseSetting("Subscription:Enforce", enforce ? "true" : "false");
            builder.UseSetting("Subscription:AllowStubPayments", "true");
            builder.UseSetting("RateLimits:AdminLookupPer10Minutes", (lookupLimit ?? 100000).ToString());
        });

    private static async Task<(HttpClient Phone, AuthenticationResponseDto Owner)> OwnerAsync(
        WebApplicationFactory<Program> host)
    {
        var id = Guid.NewGuid().ToString("N");
        var owner = await (await host.CreateClient().PostAsJsonAsync("auth/register",
                new RegisterDto($"Owner {id}", $"owner-{id}@itest.local", TestCompany.Password, $"co-{id}")))
            .ReadAsync<AuthenticationResponseDto>();
        var phone = host.CreateClient();
        phone.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", owner.AccessToken);
        return (phone, owner);
    }

    private static HttpClient Browser(WebApplicationFactory<Program> host)
    {
        var client = host.CreateClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd(Chrome);
        return client;
    }

    private static async Task<AdminLoginStartedDto> RequestAsync(HttpClient browser) =>
        await (await browser.PostAsync("auth/admin-login/request", null)).ReadAsync<AdminLoginStartedDto>();

    private static Task<HttpResponseMessage> CompleteAsync(HttpClient browser, AdminLoginStartedDto started,
        string? secret = null) =>
        browser.PostAsJsonAsync("auth/admin-login/complete",
            new AdminLoginCompleteDto(started.RequestId, secret ?? started.Secret));

    [Fact]
    public async Task The_password_no_longer_opens_the_panel_but_the_phone_still_signs_in()
    {
        await using var host = Host();
        var (_, owner) = await OwnerAsync(host);

        var panel = await host.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(owner.Email, TestCompany.Password, "admin"));
        var phone = await host.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(owner.Email, TestCompany.Password));

        Assert.Equal(HttpStatusCode.Forbidden, panel.StatusCode);
        Assert.Equal(HttpStatusCode.OK, phone.StatusCode);
        // Сторінка входу дізнається про це заздалегідь і не показує форму пароля.
        var methods = await host.CreateClient().GetFromJsonAsync<global::Api.Controllers.AdminLoginMethodsDto>(
            "auth/admin-login/methods");
        Assert.False(methods!.Password);
    }

    [Fact]
    public async Task The_code_is_confirmed_in_the_phone_and_the_browser_gets_one_session()
    {
        await using var host = Host();
        var (phone, owner) = await OwnerAsync(host);
        var browser = Browser(host);

        var started = await RequestAsync(browser);
        var waiting = await CompleteAsync(browser, started);

        Assert.Matches(@"^\d{6}$", started.Code);
        Assert.NotEqual(started.Code, started.Secret);
        Assert.Equal(DateTime.UtcNow.AddMinutes(2), started.ExpiresAt, TimeSpan.FromSeconds(10));
        Assert.Equal(HttpStatusCode.Accepted, waiting.StatusCode);

        // Застосунок бачить, звідки просять вхід.
        var info = await (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code)))
            .ReadAsync<AdminLoginInfoDto>();
        Assert.Equal("Chrome · Windows", info.Browser);
        Assert.Equal(started.RequestId, info.RequestId);
        Assert.Equal(HttpStatusCode.Accepted, (await CompleteAsync(browser, started)).StatusCode);

        (await phone.PostAsync($"auth/admin-login/{info.RequestId}/approve", null)).EnsureSuccessStatusCode();
        var done = await CompleteAsync(browser, started);
        var auth = await done.ReadAsync<AuthenticationResponseDto>();

        Assert.Equal(owner.Id, auth.Id);
        Assert.Null(auth.RefreshToken);
        Assert.Contains(done.Headers.GetValues("Set-Cookie"), c => c.StartsWith("toolsnap_refresh="));
        var panel = host.CreateClient();
        panel.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await panel.GetAsync("users")).StatusCode);

        // Токен видається лише раз, і код більше не знаходиться.
        Assert.Equal(HttpStatusCode.NotFound, (await CompleteAsync(browser, started)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code))).StatusCode);
    }

    [Fact]
    public async Task One_approval_gives_one_session_even_when_completed_in_parallel()
    {
        await using var host = Host();
        var (phone, _) = await OwnerAsync(host);
        var browser = Browser(host);
        var started = await RequestAsync(browser);
        // Прогрів: без нього перший запит випереджає решту, і одночасності немає.
        await Task.WhenAll(Enumerable.Range(0, 16).Select(_ => CompleteAsync(browser, started)));
        (await phone.PostAsync($"auth/admin-login/{started.RequestId}/approve", null)).EnsureSuccessStatusCode();

        var answers = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() => CompleteAsync(browser, started))));

        Assert.Single(answers, a => a.StatusCode == HttpStatusCode.OK);
    }

    [Fact]
    public async Task Knowing_the_code_is_not_enough_to_get_the_session()
    {
        await using var host = Host();
        var (phone, _) = await OwnerAsync(host);
        var browser = Browser(host);
        var started = await RequestAsync(browser);
        var info = await (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code)))
            .ReadAsync<AdminLoginInfoDto>();
        (await phone.PostAsync($"auth/admin-login/{info.RequestId}/approve", null)).EnsureSuccessStatusCode();

        // Код і номер запиту бачать і ті, хто стоїть поруч; секрет — лише браузер.
        foreach (var guess in new[] { started.Code, "00000000", "x" })
            Assert.Equal(HttpStatusCode.NotFound, (await CompleteAsync(browser, started, guess)).StatusCode);

        // П'ять хибних спроб гасять запит, навіть якщо далі секрет правильний.
        Assert.Equal(HttpStatusCode.NotFound, (await CompleteAsync(browser, started, "y")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await CompleteAsync(browser, started, "z")).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await CompleteAsync(browser, started)).StatusCode);
    }

    [Fact]
    public async Task A_denied_or_expired_request_never_gives_a_session()
    {
        await using var host = Host();
        var (phone, _) = await OwnerAsync(host);
        var browser = Browser(host);

        var denied = await RequestAsync(browser);
        var deniedInfo = await (await phone.PostAsJsonAsync("auth/admin-login/lookup",
            new AdminLoginLookupDto(denied.Code))).ReadAsync<AdminLoginInfoDto>();
        (await phone.PostAsync($"auth/admin-login/{deniedInfo.RequestId}/deny", null)).EnsureSuccessStatusCode();

        var expired = await RequestAsync(browser);
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.AdminLoginRequests.Where(r => r.Id == expired.RequestId)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExpiresAt, DateTime.UtcNow.AddSeconds(-5)));
        }

        Assert.Equal(HttpStatusCode.Forbidden, (await CompleteAsync(browser, denied)).StatusCode);
        Assert.Equal(HttpStatusCode.Gone, (await CompleteAsync(browser, expired)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(expired.Code))).StatusCode);
    }

    [Fact]
    public async Task Only_an_owner_or_admin_confirms_and_only_for_themselves()
    {
        await using var host = Host();
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var (phone, owner) = await OwnerAsync(host);
        var browser = Browser(host);
        var started = await RequestAsync(browser);

        var asWorker = await worker.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code));
        var anonymous = await host.CreateClient().PostAsJsonAsync("auth/admin-login/lookup",
            new AdminLoginLookupDto(started.Code));
        Assert.Equal(HttpStatusCode.Forbidden, asWorker.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var info = await (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code)))
            .ReadAsync<AdminLoginInfoDto>();
        Assert.Equal(HttpStatusCode.Forbidden,
            (await worker.PostAsync($"auth/admin-login/{info.RequestId}/approve", null)).StatusCode);
        (await phone.PostAsync($"auth/admin-login/{info.RequestId}/approve", null)).EnsureSuccessStatusCode();

        // Сесію отримує той, хто підтвердив.
        var auth = await (await CompleteAsync(browser, started)).ReadAsync<AuthenticationResponseDto>();
        Assert.Equal(owner.Id, auth.Id);
    }

    [Fact]
    public async Task Only_a_hash_of_the_code_is_stored_and_lookups_are_limited()
    {
        await using var host = Host(lookupLimit: 3);
        var (phone, _) = await OwnerAsync(host);
        var started = await RequestAsync(Browser(host));

        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var stored = await context.AdminLoginRequests.AsNoTracking().SingleAsync(r => r.Id == started.RequestId);
            Assert.DoesNotContain(started.Code, stored.CodeHash);
            Assert.DoesNotContain(started.Secret, stored.SecretHash);
        }

        var codes = new[] { "000001", "000002", "000003", "000004" };
        var statuses = new List<HttpStatusCode>();
        foreach (var code in codes)
            statuses.Add((await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(code))).StatusCode);

        Assert.Equal([HttpStatusCode.NotFound, HttpStatusCode.NotFound, HttpStatusCode.NotFound,
            HttpStatusCode.TooManyRequests], statuses);
    }

    [Fact]
    public async Task The_panel_needs_a_paid_subscription_but_stays_open_for_viewing_after_it_ends()
    {
        await using var host = Host(enforce: true);
        var (phone, owner) = await OwnerAsync(host);
        var browser = Browser(host);
        var started = await RequestAsync(browser);

        // Без оплати (демо) підтвердити вхід не можна.
        var demo = await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code));
        Assert.Equal(HttpStatusCode.PaymentRequired, demo.StatusCode);

        (await phone.PostAsJsonAsync("subscription/pay", new PayDto("month"))).EnsureSuccessStatusCode();
        var info = await (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(started.Code)))
            .ReadAsync<AdminLoginInfoDto>();
        (await phone.PostAsync($"auth/admin-login/{info.RequestId}/approve", null)).EnsureSuccessStatusCode();
        var auth = await (await CompleteAsync(browser, started)).ReadAsync<AuthenticationResponseDto>();

        // Після обмеження вхід лишається: для перегляду й оплати.
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await context.Subscriptions.IgnoreQueryFilters().Where(s => s.CompanyId == owner.CompanyId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ActiveUntil, DateTime.UtcNow.AddDays(-60)));
        }

        var again = await RequestAsync(browser);
        var againInfo = await (await phone.PostAsJsonAsync("auth/admin-login/lookup", new AdminLoginLookupDto(again.Code)))
            .ReadAsync<AdminLoginInfoDto>();
        Assert.Equal(HttpStatusCode.NoContent,
            (await phone.PostAsync($"auth/admin-login/{againInfo.RequestId}/approve", null)).StatusCode);
        var panel = host.CreateClient();
        panel.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        Assert.Equal(HttpStatusCode.OK, (await panel.GetAsync("users")).StatusCode);
        Assert.Equal(HttpStatusCode.PaymentRequired, (await panel.PostAsJsonAsync("users",
            new CreateUserDto("Новий", $"w{Guid.NewGuid():N}"[..14], Guid.NewGuid()))).StatusCode);
    }
}
