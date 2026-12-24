using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Npgsql;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Працівник без email: логін, телефон, тимчасовий пароль.</summary>
[Collection(ApiCollection.Name)]
public class WorkerLoginTests(ApiFactory factory)
{
    private static string Username() => $"w{Guid.NewGuid():N}"[..20];

    private static string Phone() => $"067{Random.Shared.Next(0, 10_000_000):D7}";

    private static async Task<UserDto> CreateAsync(
        TestCompany company, string username, string? phone = null, string? email = null,
        string name = "Іван Монтажник") =>
        await (await company.Client.PostAsJsonAsync("users",
                new CreateUserDto(name, username, await company.RoleIdAsync("worker"), email, phone)))
            .ReadAsync<UserDto>();

    private Task<HttpResponseMessage> SignInAsync(string login, string password, string? client = null) =>
        factory.CreateClient().PostAsJsonAsync("auth/login",
            new global::Api.DTOs.LoginDto(null, password, client, Login: login));

    private HttpClient Authorized(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    [Fact]
    public async Task A_worker_without_email_signs_in_by_username_or_phone()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var username = Username();
        var phone = Phone();

        var worker = await CreateAsync(company, username.ToUpperInvariant(), phone);
        var password = worker.TemporaryPassword!;

        Assert.Null(worker.Email);
        Assert.Equal(username, worker.Username);
        Assert.Equal("+38" + phone, worker.Phone);
        foreach (var login in new[] { username, phone, "+38" + phone, $"+38 ({phone[..3]}) {phone[3..]}" })
        {
            var auth = await (await SignInAsync(login, password)).ReadAsync<AuthenticationResponseDto>();
            Assert.Equal(worker.Id, auth.Id);
            Assert.True(auth.MustChangePassword);
        }
    }

    [Fact]
    public async Task With_a_temporary_password_only_the_password_change_is_allowed()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = await CreateAsync(company, Username());
        var auth = await (await SignInAsync(worker.Username!, worker.TemporaryPassword!))
            .ReadAsync<AuthenticationResponseDto>();
        var client = Authorized(auth.AccessToken);

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("auth/profile")).StatusCode);

        var changed = await client.PatchAsJsonAsync($"users/{worker.Id}/change-password",
            new ChangePasswordDto(worker.TemporaryPassword!, "Own-password-1"));

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("tools")).StatusCode);
        var again = await (await SignInAsync(worker.Username!, "Own-password-1"))
            .ReadAsync<AuthenticationResponseDto>();
        Assert.False(again.MustChangePassword);
    }

    [Fact]
    public async Task Taken_logins_are_reported_instead_of_failing()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        var username = Username();
        var phone = Phone();
        await CreateAsync(company, username, phone, $"{username}@itest.local");
        var role = await other.RoleIdAsync("worker");

        // Логіни унікальні в усій системі, а не лише в межах компанії.
        foreach (var dto in new[]
                 {
                     new CreateUserDto("Другий", username.ToUpperInvariant(), role),
                     new CreateUserDto("Третій", Username(), role, Phone: "+38" + phone),
                     new CreateUserDto("Четвертий", Username(), role, $"{username}@ITEST.local")
                 })
            Assert.Equal(HttpStatusCode.Conflict, (await other.Client.PostAsJsonAsync("users", dto)).StatusCode);
    }

    [Fact]
    public async Task Taken_logins_cannot_be_looked_up_without_end()
    {
        await using var host = factory.WithWebHostBuilder(b => b.UseSetting("Login:MaxTakenLogins", "3"));
        var company = await TestCompany.RegisterAsync(factory);
        var (stranger, _) = await (await TestCompany.RegisterAsync(factory)).AddUserAsync("worker");
        var (worker, signedIn) = await company.AddUserAsync("worker");
        var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = signedIn.DefaultRequestHeaders.Authorization;
        async Task<HttpStatusCode> RenameAsync(string username) => (await client.PutAsJsonAsync($"users/{worker.Id}",
            new UpdateUserDto(worker.FullName, null, null, username, null))).StatusCode;

        // Вільні імена спроб не витрачають.
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.OK, await RenameAsync($"free{Guid.NewGuid():N}"[..20]));
        for (var i = 0; i < 3; i++)
            Assert.Equal(HttpStatusCode.Conflict, await RenameAsync(stranger.Username!));

        Assert.Equal((HttpStatusCode)429, await RenameAsync(stranger.Username!));
        // Межа стосується лише логінів: виправити ім'я можна й далі.
        Assert.Equal(HttpStatusCode.OK, (await client.PutAsJsonAsync($"users/{worker.Id}",
            new UpdateUserDto("Нове Ім'я"))).StatusCode);
    }

    [Fact]
    public async Task Two_workers_may_share_a_name_and_a_bad_username_is_refused()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await CreateAsync(company, Username(), name: "Іван Петренко");
        await CreateAsync(company, Username(), name: "Іван Петренко");

        var role = await company.RoleIdAsync("worker");
        foreach (var bad in new[] { "ab", "1ivan", "іван", "has space", "a@b" })
            Assert.Equal(HttpStatusCode.BadRequest,
                (await company.Client.PostAsJsonAsync("users", new CreateUserDto("Хтось", bad, role))).StatusCode);
    }

    [Fact]
    public async Task Phones_are_unreadable_in_the_database()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var phone = Phone();
        var worker = await CreateAsync(company, Username(), phone);

        await using var connection = new NpgsqlConnection(await TestDatabase.ReadyAsync());
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(
            "select phone, phone_lookup, email, email_lookup from users where id = @id", connection);
        command.Parameters.AddWithValue("id", worker.Id);
        await using var reader = await command.ExecuteReaderAsync();
        Assert.True(await reader.ReadAsync());

        Assert.StartsWith("enc:v1:", reader.GetString(0));
        Assert.Equal(TestDatabase.Protector.Lookup("+38" + phone), reader.GetString(1));
        Assert.True(reader.IsDBNull(2));
        Assert.True(reader.IsDBNull(3));
    }

    [Fact]
    public async Task A_reset_signs_the_worker_out_and_issues_a_new_temporary_password()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, client) = await company.AddUserAsync("worker");

        var reset = await (await company.Client.PostAsync($"users/{worker.Id}/reset-password", null))
            .ReadAsync<TemporaryPasswordDto>();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("tools")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await SignInAsync(worker.Email!, TestCompany.Password)).StatusCode);
        var auth = await (await SignInAsync(worker.Email!, reset.TemporaryPassword))
            .ReadAsync<AuthenticationResponseDto>();
        Assert.True(auth.MustChangePassword);
    }

    [Fact]
    public async Task Only_someone_above_may_reset_a_password()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        var (admin, adminClient) = await company.AddUserAsync("admin");
        var (secondAdmin, _) = await company.AddUserAsync("admin");
        var (worker, workerClient) = await company.AddUserAsync("worker");

        Task<HttpResponseMessage> Reset(HttpClient client, Guid id) =>
            client.PostAsync($"users/{id}/reset-password", null);

        Assert.Equal(HttpStatusCode.Forbidden, (await Reset(workerClient, admin.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Reset(adminClient, secondAdmin.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Reset(adminClient, admin.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Reset(adminClient, company.Owner.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Reset(other.Client, worker.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Reset(adminClient, worker.Id)).StatusCode);
    }

    [Fact]
    public async Task A_worker_does_not_see_the_logins_of_others()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var colleague = await CreateAsync(company, Username(), Phone());
        var (_, worker) = await company.AddUserAsync("worker");

        var seen = (await (await worker.GetAsync("users")).ReadAsync<List<UserDto>>())
            .Single(u => u.Id == colleague.Id);

        Assert.Null(seen.Username);
        Assert.Null(seen.Phone);
        Assert.Null(seen.Email);
    }

    [Fact]
    public async Task An_update_keeps_what_it_does_not_mention_and_removes_what_it_empties()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var username = Username();
        var worker = await CreateAsync(company, username, Phone(), $"{username}@itest.local");

        var kept = await (await company.Client.PutAsJsonAsync($"users/{worker.Id}",
            new { fullName = "Нове імʼя" })).ReadAsync<UserDto>();
        var emptied = await (await company.Client.PutAsJsonAsync($"users/{worker.Id}",
            new UpdateUserDto("Нове імʼя", "", Phone: ""))).ReadAsync<UserDto>();
        var nothingLeft = await company.Client.PutAsJsonAsync($"users/{worker.Id}",
            new UpdateUserDto("Нове імʼя", Username: ""));

        Assert.Equal(worker.Email, kept.Email);
        Assert.Equal(worker.Phone, kept.Phone);
        Assert.Null(emptied.Email);
        Assert.Null(emptied.Phone);
        Assert.Equal(username, emptied.Username);
        Assert.Equal(HttpStatusCode.BadRequest, nothingLeft.StatusCode);
    }
}
