using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Порції списків: пошук, фільтр і сортування — по всьому списку, віддається частина.</summary>
[Collection(ApiCollection.Name)]
public class ListChunkTests(ApiFactory factory)
{
    private static async Task<(List<string> Names, string? Range)> UsersAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"users?{query}");
        response.EnsureSuccessStatusCode();
        var rows = await response.ReadAsync<List<UserDto>>();
        return (rows.Select(u => u.FullName).ToList(),
            response.Content.Headers.TryGetValues("Content-Range", out var range) ? range.Single() : null);
    }

    [Fact]
    public async Task A_list_is_searched_filtered_sorted_and_returned_in_chunks()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var worker = await company.RoleIdAsync("worker");
        foreach (var name in new[] { "Ярослав Пошуковий", "Андрій Пошуковий", "Єва Пошукова", "Борис Інший" })
            (await company.Client.PostAsJsonAsync("users", new CreateUserDto(
                name, $"u{Guid.NewGuid().ToString("N")[..20]}", worker))).EnsureSuccessStatusCode();

        const string filter = "q=пошуков&_sort=fullName&_order=ASC";
        var first = await UsersAsync(company.Client, $"{filter}&_from=0&_take=2");
        var second = await UsersAsync(company.Client, $"{filter}&_from=2&_take=2");

        // Українська абетка: «Є» перед «Я», а не після.
        Assert.Equal(["Андрій Пошуковий", "Єва Пошукова"], first.Names);
        Assert.Equal(["Ярослав Пошуковий"], second.Names);
        Assert.Equal("items 0-1/3", first.Range);
        Assert.Equal("items 2-2/3", second.Range);

        var byRole = await UsersAsync(company.Client, $"roleId={worker}&_from=0&_take=50&_sort=fullName&_order=DESC");
        Assert.Equal(["Ярослав Пошуковий", "Єва Пошукова", "Борис Інший", "Андрій Пошуковий"], byRole.Names);

        // Без _take — увесь список, як і раніше.
        Assert.Equal(5, (await UsersAsync(company.Client, "q=пошуков")).Names.Count);
    }

    [Fact]
    public async Task Another_company_never_appears_in_a_chunk()
    {
        var mine = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);

        var response = await mine.Client.GetAsync($"users?q={other.Owner.FullName}&_from=0&_take=50");
        var rows = await response.ReadAsync<List<UserDto>>();

        Assert.DoesNotContain(rows, u => u.Id == other.Owner.Id);
    }
}
