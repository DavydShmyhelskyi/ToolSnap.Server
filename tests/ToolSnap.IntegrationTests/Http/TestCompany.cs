using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Domain.Models.Roles;
using Domain.Models.Users;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Нова компанія, зареєстрована через API, з клієнтом її власника.</summary>
public sealed class TestCompany
{
    public const string Password = "Passw0rd-itest";

    private readonly ApiFactory _factory;
    private string? _developerEmail;

    private TestCompany(ApiFactory factory, AuthenticationResponseDto owner, HttpClient client)
    {
        _factory = factory;
        Owner = owner;
        Client = client;
    }

    public AuthenticationResponseDto Owner { get; }

    /// <summary>Клієнт із токеном того, хто зареєстрував компанію.</summary>
    public HttpClient Client { get; }

    public static async Task<TestCompany> RegisterAsync(ApiFactory factory)
    {
        var id = Guid.NewGuid().ToString("N");
        var response = await factory.CreateClient().PostAsJsonAsync("auth/register",
            new RegisterDto($"Owner {id}", $"owner-{id}@itest.local", Password, CompanyName: $"co-{id}"));
        var owner = await response.ReadAsync<AuthenticationResponseDto>();
        return new TestCompany(factory, owner, Authorized(factory, owner.AccessToken));
    }

    public async Task<Guid> RoleIdAsync(string title)
    {
        var roles = await (await Client.GetAsync("roles")).ReadAsync<List<RoleDto>>();
        return roles.Single(r => r.Title == title).Id;
    }

    /// <summary>
    /// Працівник із заданою роллю та клієнт з його токеном. Тимчасовий пароль
    /// уже замінено на <see cref="Password"/>, як після першого входу.
    /// </summary>
    public async Task<(UserDto User, HttpClient Client)> AddUserAsync(string role)
    {
        var id = Guid.NewGuid().ToString("N");
        var email = $"{role}-{id}@itest.local";
        var created = await Client.PostAsJsonAsync("users",
            new CreateUserDto($"{role} {id}", $"u{id[..20]}", await RoleIdAsync(role), email));
        var user = await created.ReadAsync<UserDto>();

        var first = await LoginAsync(email, user.TemporaryPassword!);
        var changed = await first.PatchAsJsonAsync($"users/{user.Id}/change-password",
            new ChangePasswordDto(user.TemporaryPassword!, Password));
        await changed.ReadAsync<UserDto>();

        return (user, first);
    }

    /// <summary>
    /// Розробник застосунку, чия службова компанія — ця: у нього власна презентація, і тести не
    /// ділять одну на всіх. Через API цю роль не призначити, тому міняємо її в базі.
    /// </summary>
    public async Task<HttpClient> DeveloperAsync()
    {
        if (_developerEmail is null)
        {
            var (user, _) = await AddUserAsync("worker");
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var role = await db.Roles.Where(r => r.Title == RoleNames.AppDeveloper).Select(r => r.Id).SingleAsync();
            await db.Users.IgnoreQueryFilters().Where(u => u.Id == new UserId(user.Id))
                .ExecuteUpdateAsync(set => set.SetProperty(u => u.RoleId, role));
            _developerEmail = user.Email;
        }

        return await LoginAsync(_developerEmail!);
    }

    public async Task<HttpClient> LoginAsync(string email, string password = Password)
    {
        var response = await _factory.CreateClient()
            .PostAsJsonAsync("auth/login", new global::Api.DTOs.LoginDto(email, password));
        var auth = await response.ReadAsync<AuthenticationResponseDto>();
        return Authorized(_factory, auth.AccessToken);
    }

    private static HttpClient Authorized(ApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

public static class HttpResponseExtensions
{
    /// <summary>Тіло успішної відповіді; на помилку тест падає з її текстом.</summary>
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode,
            $"{response.RequestMessage!.Method} {response.RequestMessage.RequestUri} -> " +
            $"{(int)response.StatusCode}: {body}");
        return (await response.Content.ReadFromJsonAsync<T>())!;
    }
}
