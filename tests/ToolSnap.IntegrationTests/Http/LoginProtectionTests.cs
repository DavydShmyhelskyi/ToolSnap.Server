using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Common.Security;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class LoginProtectionTests(ApiFactory factory)
{
    private WebApplicationFactory<Program> Host(string allowPassword = "true") =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AdminLogin:AllowPassword", allowPassword);
            builder.UseSetting("Login:MaxFailures", "3");
        });

    private static async Task<AuthenticationResponseDto> OwnerAsync(HttpClient client)
    {
        var id = Guid.NewGuid().ToString("N");
        return await (await client.PostAsJsonAsync("auth/register",
                new RegisterDto($"Owner {id}", $"owner-{id}@itest.local", TestCompany.Password, $"co-{id}")))
            .ReadAsync<AuthenticationResponseDto>();
    }

    private static async Task<(HttpStatusCode Status, string Body)> LoginAsync(
        HttpClient client, string login, string password, string? kind = null)
    {
        var response = await client.PostAsJsonAsync("auth/login", new LoginDto(login, password, kind));
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Without_a_setting_the_password_opens_the_panel_outside_development()
    {
        await using var host = Host(allowPassword: "");
        var client = host.CreateClient();

        var methods = await client.GetFromJsonAsync<global::Api.Controllers.AdminLoginMethodsDto>(
            "auth/admin-login/methods");

        Assert.True(methods!.Password);
    }

    [Fact]
    public async Task Failures_lock_the_login_the_same_way_whether_the_account_exists_or_not()
    {
        await using var host = Host();
        var client = host.CreateClient();
        var owner = await OwnerAsync(client);
        var stranger = $"nobody-{Guid.NewGuid():N}@itest.local";

        var known = new List<(HttpStatusCode, string)>();
        var unknown = new List<(HttpStatusCode, string)>();
        for (var i = 0; i < 4; i++)
        {
            known.Add(await LoginAsync(client, owner.Email!, "wrong-password-1"));
            unknown.Add(await LoginAsync(client, stranger, "wrong-password-1"));
        }

        Assert.Equal(known, unknown);
        Assert.Equal(HttpStatusCode.Unauthorized, known[2].Item1);
        Assert.Equal(HttpStatusCode.TooManyRequests, known[3].Item1);
        // Заблоковано й правильний пароль, і панель, і застосунок; інший регістр не допомагає.
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await LoginAsync(client, owner.Email!.ToUpperInvariant(), TestCompany.Password, "admin")).Status);
        Assert.Equal(HttpStatusCode.TooManyRequests,
            (await LoginAsync(client, owner.Email!, TestCompany.Password)).Status);
    }

    [Fact]
    public async Task A_successful_login_starts_the_count_again()
    {
        await using var host = Host();
        var client = host.CreateClient();
        var owner = await OwnerAsync(client);

        for (var round = 0; round < 2; round++)
        {
            await LoginAsync(client, owner.Email!, "wrong-password-1");
            await LoginAsync(client, owner.Email!, "wrong-password-1");
            Assert.Equal(HttpStatusCode.OK,
                (await LoginAsync(client, owner.Email!, TestCompany.Password)).Status);
        }
    }

    [Fact]
    public async Task Nobody_guesses_a_password_through_the_change_form()
    {
        await using var host = Host();
        var company = await TestCompany.RegisterAsync(factory);
        var (_, adminClient) = await company.AddUserAsync("admin");
        var admin = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = adminClient.DefaultRequestHeaders.Authorization;
        var owner = host.CreateClient();
        owner.DefaultRequestHeaders.Authorization = company.Client.DefaultRequestHeaders.Authorization;
        var route = $"users/{company.Owner.Id}/change-password";

        // Навіть із правильним паролем власника компанії адміністратор його не змінить і телефон свій не підставить.
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PatchAsJsonAsync(route,
            new ChangePasswordDto(TestCompany.Password, "Passw0rd-new"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.PatchAsJsonAsync($"users/{company.Owner.Id}/fcm-token",
            new { fcmToken = "phone" })).StatusCode);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 4; i++)
            statuses.Add((await owner.PatchAsJsonAsync(route, new ChangePasswordDto("Wrong-1", "Passw0rd-new"))).StatusCode);

        Assert.Equal([HttpStatusCode.BadRequest, HttpStatusCode.BadRequest, HttpStatusCode.BadRequest,
            HttpStatusCode.TooManyRequests], statuses);
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    [Fact]
    public void The_lock_expires_and_many_addresses_share_the_login_limit()
    {
        var clock = new Clock();
        var attempts = new LoginAttempts(
            new LoginAttemptSettings { MaxFailures = 2, MaxFailuresPerLogin = 4, LockoutMinutes = 15 }, clock);

        Assert.True(attempts.TryBegin("+380671234567", "a"));
        Assert.True(attempts.TryBegin("067 123-45-67", "a"));
        Assert.False(attempts.TryBegin("0671234567", "a"));
        // Інша адреса ще має свої спроби, доки не вичерпано спільний ліміт логіна.
        Assert.True(attempts.TryBegin("0671234567", "b"));
        Assert.True(attempts.TryBegin("0671234567", "b"));
        Assert.False(attempts.TryBegin("0671234567", "c"));

        clock.Now = clock.Now.AddMinutes(16);
        Assert.True(attempts.TryBegin("0671234567", "a"));
    }
}
