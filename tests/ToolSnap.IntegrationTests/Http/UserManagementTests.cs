using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class UserManagementTests(ApiFactory factory)
{
    private static async Task OkAsync(Task<HttpResponseMessage> request, string action)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode,
            $"{action}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private static async Task<UserDto> StoredAsync(HttpClient client, Guid id)
        => await (await client.GetAsync($"users/{id}")).ReadAsync<UserDto>();

    [Theory]
    [InlineData("admin")]
    [InlineData("worker")]
    public async Task The_owner_can_manage_another_user(string role)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var user = (await company.AddUserAsync(role)).User;
        var newEmail = $"changed-{Guid.NewGuid():N}@itest.local";

        await OkAsync(client.PatchAsync($"users/{user.Id}/deactivate", null), "deactivate");
        Assert.False((await StoredAsync(client, user.Id)).IsActive);
        await OkAsync(client.PatchAsync($"users/{user.Id}/activate", null), "activate");
        await OkAsync(client.PatchAsync($"users/{user.Id}/confirm-email", null), "confirm-email");
        await OkAsync(client.PutAsJsonAsync($"users/{user.Id}",
            new UpdateUserDto("Нове імʼя", newEmail, null)), "update");

        var stored = await StoredAsync(client, user.Id);
        Assert.True(stored.IsActive);
        Assert.Equal("Нове імʼя", stored.FullName);
        Assert.Equal(newEmail, stored.Email);
        Assert.Equal(user.RoleId, stored.RoleId);
    }

    [Fact]
    public async Task The_owner_can_change_a_role_and_delete_a_user()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var user = (await company.AddUserAsync("worker")).User;
        var admin = await company.RoleIdAsync("admin");

        await OkAsync(client.PutAsJsonAsync($"users/{user.Id}",
            new UpdateUserDto(user.FullName, user.Email, admin)), "change role");
        Assert.Equal(admin, (await StoredAsync(client, user.Id)).RoleId);

        await OkAsync(client.DeleteAsync($"users/{user.Id}"), "delete");
    }
}
