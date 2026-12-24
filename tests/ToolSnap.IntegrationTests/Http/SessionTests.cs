using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Common;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Npgsql;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class SessionTests(ApiFactory factory)
{
    // Secure-cookie ходить лише по HTTPS.
    private HttpClient Https() => factory.CreateClient(
        new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });

    private static HttpClient With(HttpClient client, string accessToken)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private async Task<AuthenticationResponseDto> SignInAsync(string email, string password = TestCompany.Password)
        => await (await factory.CreateClient().PostAsJsonAsync("auth/login", new global::Api.DTOs.LoginDto(email, password)))
            .ReadAsync<AuthenticationResponseDto>();

    private async Task<HttpStatusCode> ProfileAsync(string accessToken)
        => (await With(factory.CreateClient(), accessToken).GetAsync("auth/profile")).StatusCode;

    private Task<HttpResponseMessage> RefreshAsync(string? refreshToken)
        => factory.CreateClient().PostAsJsonAsync("auth/refresh", new RefreshTokenDto(refreshToken));

    [Fact]
    public async Task Admin_refresh_token_lives_only_in_a_protected_cookie()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var panel = Https();

        var login = await panel.PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(company.Owner.Email, TestCompany.Password, "admin"));
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie")).ToLowerInvariant();
        var signedIn = await login.ReadAsync<AuthenticationResponseDto>();
        var refreshed = await (await panel.PostAsJsonAsync("auth/refresh", new RefreshTokenDto()))
            .ReadAsync<AuthenticationResponseDto>();

        Assert.Null(signedIn.RefreshToken);
        Assert.Null(refreshed.RefreshToken);
        Assert.Equal("owner", refreshed.Role);
        foreach (var attribute in new[] { "httponly", "secure", "samesite=strict", "path=/auth" })
            Assert.Contains(attribute, cookie);

        var logout = await panel.PostAsJsonAsync("auth/revoke", new RefreshTokenDto());
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(refreshed.AccessToken));
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await panel.PostAsJsonAsync("auth/refresh", new RefreshTokenDto())).StatusCode);
    }

    // Тіла запитів — такі, як їх надсилає Flutter-застосунок: без client і device_name.
    [Fact]
    public async Task The_phone_app_signs_in_refreshes_and_signs_out_as_before()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var phone = factory.CreateClient();

        var signedIn = await (await phone.PostAsJsonAsync("auth/login",
                new { email = company.Owner.Email, password = TestCompany.Password }))
            .ReadAsync<AuthenticationResponseDto>();
        var refreshed = await (await phone.PostAsJsonAsync("auth/refresh",
                new { refreshToken = signedIn.RefreshToken }))
            .ReadAsync<AuthenticationResponseDto>();
        var logout = await phone.PostAsJsonAsync("auth/revoke", new { refreshToken = refreshed.RefreshToken });

        Assert.NotNull(refreshed.RefreshToken);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(refreshed.AccessToken));
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(refreshed.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task A_worker_cannot_open_an_admin_session()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = (await company.AddUserAsync("worker")).User;

        var response = await factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password, "admin"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Each_device_has_its_own_session_and_can_be_switched_off()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = (await company.AddUserAsync("worker")).User;
        var phone = await SignInAsync(worker.Email);
        var tablet = await SignInAsync(worker.Email);

        var sessions = await (await With(factory.CreateClient(), phone.AccessToken)
            .GetAsync($"users/{worker.Id}/sessions")).ReadAsync<List<UserSessionDto>>();
        var phoneSession = sessions.Single(s => s.IsCurrent);
        var revoke = await company.Client.DeleteAsync($"users/{worker.Id}/sessions/{phoneSession.Id}");

        Assert.Equal(HttpStatusCode.NoContent, revoke.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(phone.AccessToken));
        // 403, а не 401: телефон за цим стирає свої дані, а не просить пароль.
        Assert.Equal(HttpStatusCode.Forbidden, (await RefreshAsync(phone.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, await ProfileAsync(tablet.AccessToken));
        Assert.Equal(HttpStatusCode.OK, (await RefreshAsync(tablet.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task A_worker_cannot_see_the_devices_of_others()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");

        var response = await worker.GetAsync($"users/{company.Owner.Id}/sessions");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Deactivation_closes_the_sessions_at_once()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = (await company.AddUserAsync("worker")).User;
        var phone = await SignInAsync(worker.Email);

        var deactivated = await company.Client.PatchAsync($"users/{worker.Id}/deactivate", null);
        Assert.True(deactivated.IsSuccessStatusCode,
            $"{deactivated.StatusCode} {await deactivated.Content.ReadAsStringAsync()}");

        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(phone.AccessToken));
        Assert.Equal(HttpStatusCode.Forbidden, (await RefreshAsync(phone.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Password_change_keeps_this_device_and_closes_the_rest()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await SignInAsync(company.Owner.Email);

        var response = await company.Client.PatchAsJsonAsync($"users/{company.Owner.Id}/change-password",
            new ChangePasswordDto(TestCompany.Password, "Passw0rd-new1"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await company.Client.GetAsync("auth/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(other.AccessToken));
    }

    [Fact]
    public async Task The_previous_token_still_works_for_a_moment_but_older_ones_do_not()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var first = company.Owner.RefreshToken;

        var second = await (await RefreshAsync(first)).ReadAsync<AuthenticationResponseDto>();
        var repeated = await RefreshAsync(first);

        Assert.Equal(HttpStatusCode.OK, repeated.StatusCode);
        // Тепер попередній — другий, а перший уже ні поточний, ні попередній.
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(first)).StatusCode);
        Assert.NotEqual(first, second.RefreshToken);
    }

    [Fact]
    public async Task A_replaced_token_shown_again_later_closes_the_session()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Sessions:RotationGraceSeconds", "0"));
        var company = await TestCompany.RegisterAsync(factory);
        var stolen = (await SignInAsync(company.Owner.Email!)).RefreshToken;
        Task<HttpResponseMessage> Refresh(string? token) =>
            host.CreateClient().PostAsJsonAsync("auth/refresh", new RefreshTokenDto(token));

        var current = await (await Refresh(stolen)).ReadAsync<AuthenticationResponseDto>();
        var replay = await Refresh(stolen);
        var after = await Refresh(current.RefreshToken);

        Assert.Equal(HttpStatusCode.Unauthorized, replay.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, await ProfileAsync(current.AccessToken));
    }

    [Fact]
    public async Task Login_attempts_are_limited()
    {
        var limited = factory.WithWebHostBuilder(b => b.UseSetting("RateLimits:LoginPerMinute", "2")).CreateClient();
        var attempt = new global::Api.DTOs.LoginDto("nobody@itest.local", "wrong-password-1");

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++)
            statuses.Add((await limited.PostAsJsonAsync("auth/login", attempt)).StatusCode);

        Assert.Equal(
            [HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests],
            statuses);
    }

    [Fact]
    public async Task Outside_development_http_is_redirected_to_https()
    {
        var client = factory.WithWebHostBuilder(b => b.UseSetting("https_port", "443"))
            .CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("tools");

        Assert.Equal(HttpStatusCode.TemporaryRedirect, response.StatusCode);
        Assert.Equal("https", response.Headers.Location!.Scheme);
    }

    [Fact]
    public async Task The_migration_hashes_old_tokens_the_same_way_as_the_application()
    {
        const string token = "dGVzdC10b2tlbi0rLz0=";
        await using var connection = new NpgsqlConnection(await TestDatabase.ReadyAsync());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "select encode(sha256(convert_to(@token, 'UTF8')), 'hex')", connection);
        command.Parameters.AddWithValue("token", token);

        Assert.Equal(SessionTokens.Hash(token), await command.ExecuteScalarAsync());
    }
}
