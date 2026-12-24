using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Domain.Models.Modules;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Зрозумілі відповіді замість 500: дубль email/логіна/телефону й видалення користувача з історією.</summary>
[Collection(ApiCollection.Name)]
public class UserErrorTests(ApiFactory factory)
{
    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    [Theory]
    [InlineData("POST", "rentals", """{"renterId":"@id","dueAt":"2030-01-01T00:00:00Z","deposit":0,"prepayment":0,"items":[null]}""", "invalid_data")]
    [InlineData("POST", "work-shifts/manual", """{"locationId":"@id","startedAt":"2026-12-01T08:00:00Z","endedAt":"2026-12-01T09:00:00Z","breaks":[null],"reason":"x"}""", "invalid_data")]
    [InlineData("POST", "tool-assignments/batch", """{"items":[null]}""", "invalid_data")]
    [InlineData("POST", "detected-tools/batch", """{"photoSessionId":"@id","items":[null]}""", "invalid_data")]
    [InlineData("POST", "sync", """{"actions":[null]}""", "invalid_data")]
    [InlineData("POST", "import/tools/preview", """{"rows":[null]}""", "invalid_data")]
    [InlineData("POST", "rentals", """{"renterId":"@renter","dueAt":"2030-01-01T00:00:00Z","deposit":99999999999999999999,"prepayment":0,"items":[{"toolId":"@tool","dailyPrice":1}]}""", "action_value_invalid")]
    [InlineData("POST", "vehicle-maintenance", """{"vehicleId":"@vehicle","kind":0,"performedAt":"2026-12-01T08:00:00Z","cost":99999999999999999999}""", "action_value_invalid")]
    [InlineData("GET", "vehicles/search?plate=%00", null, "action_value_invalid")]
    [InlineData("GET", "rentals?status=%00", null, "action_value_invalid")]
    [InlineData("GET", "work-reports?status=%00", null, "action_value_invalid")]
    [InlineData("GET", "statistics/company?to=9999-12-31", null, null)]
    [InlineData("GET", "statistics/work-time?from=0001-01-01&to=0001-01-02", null, null)]
    [InlineData("GET", "work-shifts/my?to=9999-12-31", null, null)]
    public async Task A_value_that_cannot_be_stored_is_a_mistake_in_the_request(string method, string route, string? body, string? code)
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        foreach (var module in new[] { ModuleNames.ToolRental, ModuleNames.WorkTime, ModuleNames.WorkReport })
            (await client.PutAsJsonAsync($"modules/{module}", new SetCompanyModuleDto(true))).EnsureSuccessStatusCode();
        if (body?.Contains("@renter") == true)
            body = body.Replace("@renter", (await CreatedIdAsync(client, "renters", new CreateRenterDto("Клієнт", "+380671112233", null))).ToString())
                .Replace("@tool", (await CreatedIdAsync(client, "tools", new CreateToolDto(await IdOfAsync(client, "tool-types", "дриль"),
                    null, null, await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ToString());
        if (body?.Contains("@vehicle") == true)
            body = body.Replace("@vehicle", (await CreatedIdAsync(client, "vehicles", new CreateVehicleDto(
                await IdOfAsync(client, "vehicle-categories", "бетонозмішувач"), await IdOfAsync(client, "vehicle-statuses", "в роботі"),
                null, null, $"BM{Random.Shared.Next(1000, 9999)}XX", null, 2020, 100m))).ToString());

        using var request = new HttpRequestMessage(new HttpMethod(method), route);
        if (body is not null)
            request.Content = new StringContent(body.Replace("@id", Guid.NewGuid().ToString()), System.Text.Encoding.UTF8, "application/json");
        var response = await client.SendAsync(request);

        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode} {text}");
        if (code is not null) Assert.Contains($"\"code\":\"{code}\"", text);
    }

    [Fact]
    public async Task A_second_user_with_the_same_email_login_or_phone_gets_a_clear_conflict()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var role = await company.RoleIdAsync("worker");
        var id = Guid.NewGuid().ToString("N");
        var email = $"dup-{id}@itest.local";
        var phone = $"+38067{Random.Shared.Next(1000000, 9999999)}";

        (await client.PostAsJsonAsync("users",
            new CreateUserDto("Перший", $"first{id[..12]}", role, email, phone))).EnsureSuccessStatusCode();

        var sameEmail = await client.PostAsJsonAsync("users",
            new CreateUserDto("Другий", $"second{id[..12]}", role, email.ToUpperInvariant()));
        var sameLogin = await client.PostAsJsonAsync("users",
            new CreateUserDto("Третій", $"first{id[..12]}", role, $"other-{id}@itest.local"));
        var samePhone = await client.PostAsJsonAsync("users",
            new CreateUserDto("Четвертий", $"third{id[..12]}", role, null, phone));

        foreach (var response in new[] { sameEmail, sameLogin, samePhone })
        {
            Assert.True(response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.BadRequest,
                $"очікували 409/400, отримали {(int)response.StatusCode}");
            Assert.False(string.IsNullOrWhiteSpace(await response.Content.ReadAsStringAsync()));
        }
        Assert.Contains("уже", (await sameEmail.Content.ReadAsStringAsync()), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deleting_a_user_with_history_is_a_conflict_with_a_clear_message_and_keeps_the_user()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var (worker, _) = await company.AddUserAsync("worker");

        var tool = await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), null, 1500m)))
            .ReadAsync<ToolDto>();
        var location = await CreatedIdAsync(client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(client, "location-types", "склад"), null, 50, 30));
        var session = await CreatedIdAsync(client, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(client, "action-types", "take")));
        var detected = await CreatedIdAsync(client, "detected-tools", new CreateDetectedToolDto(
            session, tool.ToolTypeId ?? await IdOfAsync(client, "tool-types", "дриль"), null, null, null, 0.9f, false));
        await CreatedIdAsync(client, "tool-assignments", new CreateToolAssignmentDto(
            detected, tool.Id, worker.Id, location, null));

        var delete = await client.DeleteAsync($"users/{worker.Id}");

        Assert.Equal(HttpStatusCode.Conflict, delete.StatusCode);
        var message = await delete.Content.ReadAsStringAsync();
        Assert.Contains("використовується", message);
        Assert.Contains("деактивуйте", message, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync($"users/{worker.Id}")).StatusCode);
    }

    [Fact]
    public async Task Deleting_a_user_without_history_still_works()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, _) = await company.AddUserAsync("worker");

        Assert.Equal(HttpStatusCode.NoContent, (await company.Client.DeleteAsync($"users/{worker.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await company.Client.GetAsync($"users/{worker.Id}")).StatusCode);
    }

    [Fact]
    public async Task A_refused_field_is_named_so_that_the_client_can_explain_it()
    {
        var company = await TestCompany.RegisterAsync(factory);
        async Task<string> RefusalAsync(string route, object body)
        {
            var response = await company.Client.PostAsJsonAsync(route, body);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var fields = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("fields");
            return string.Join("; ", fields.EnumerateArray().Select(f => $"{f.GetProperty("field")} {f.GetProperty("rule")} {f.GetProperty("params")}"));
        }

        Assert.Equal("title too_long {\"max\":\"100\"}", await RefusalAsync("tool-types", new { title = new string('я', 101) }));
        Assert.Contains("title too_short {\"min\":\"2\"}", await RefusalAsync("tool-types", new { title = "я" }));
        Assert.Contains("latitude range {\"min\":\"-90\",\"max\":\"90\"}", await RefusalAsync("locations",
            new { name = "Склад", locationTypeId = Guid.NewGuid(), latitude = 100, longitude = 0 }));
        Assert.Contains("name required {}", await RefusalAsync("locations",
            new { name = "", locationTypeId = Guid.NewGuid(), latitude = 1, longitude = 1 }));
    }
}
