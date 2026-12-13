using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Api.Modules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Http;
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
    public async Task A_filtered_and_sorted_history_counts_every_assignment()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var (worker, _) = await company.AddUserAsync("worker");
        async Task<Guid> IdOf(string list, string title) =>
            (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
                .Single(x => x.GetProperty("title").GetString() == title).GetProperty("id").GetGuid();
        async Task<Guid> Create<TBody>(string route, TBody body) =>
            (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();
        var location = await Create("locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOf("location-types", "склад"), null, 50, 30));
        var tool = await Create("tools", new CreateToolDto(await IdOf("tool-types", "дриль"), null, null,
            await IdOf("tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 100m));
        var session = await Create("photo-sessions",
            new CreatePhotoSessionDto(50, 30, await IdOf("action-types", "take")));
        var detected = await Create("detected-tools", new CreateDetectedToolDto(
            session, await IdOf("tool-types", "дриль"), null, null, null, 0.9f, false));
        var assignment = await Create("tool-assignments",
            new CreateToolAssignmentDto(detected, tool, worker.Id, location));
        using (var scope = factory.Services.CreateScope())
        {
            // Ще 600 повернутих видач тієї самої людини — копіями першої.
            var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database;
            await database.ExecuteSqlAsync(
                $"UPDATE tool_assignments SET returned_at = now() WHERE id = {assignment}");
            await database.ExecuteSqlAsync($"""
                INSERT INTO tool_assignments
                SELECT (jsonb_populate_record(a, jsonb_build_object('id', gen_random_uuid()))).*
                FROM tool_assignments a, generate_series(1, 600) WHERE a.id = {assignment}
                """);
        }

        var response = await client.GetAsync(
            $"tool-assignments?userId={worker.Id}&state=returned&_sort=dueAt&_order=ASC&_from=550&_take=50");
        response.EnsureSuccessStatusCode();

        Assert.Equal("items 550-599/601",
            response.Content.Headers.GetValues("Content-Range").Single());
    }

    private sealed record Row(string Name, Guid? ToolId, DateTime? ReturnedAt, DateTime? CancelledAt, bool IsOverdue);

    private static List<string> Names(string query)
    {
        var day = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        List<object> rows =
        [
            new Row("видано", Guid.NewGuid(), null, null, false),
            new Row("прострочено", null, null, null, true),
            new Row("повернуто", Guid.NewGuid(), day, null, false),
            new Row("скасовано", null, day.AddDays(1), day.AddDays(1), false)
        ];
        var parsed = new QueryCollection(Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(query));
        return ListChunkFilter.Apply(rows, parsed, 50).Rows.Cast<Row>().Select(r => r.Name).ToList();
    }

    [Fact]
    public void State_links_and_empty_values_are_filtered_and_sorted_like_in_the_panel()
    {
        Assert.Equal(["видано", "прострочено"], Names("?state=issued"));
        Assert.Equal(["прострочено"], Names("?state=overdue"));
        Assert.Equal(["повернуто"], Names("?state=returned"));
        Assert.Equal(["видано", "повернуто"], Names("?hasTool=true"));
        // Порожні значення — у кінці за будь-якого напрямку.
        Assert.Equal(["скасовано", "повернуто", "видано", "прострочено"], Names("?_sort=returnedAt&_order=DESC"));
        Assert.Equal(["повернуто", "скасовано", "видано", "прострочено"], Names("?_sort=returnedAt&_order=ASC"));
        // Невідомий параметр (період самого ендпоінта) нічого не відсіює.
        Assert.Equal(4, Names("?from=2026-11-01").Count);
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
