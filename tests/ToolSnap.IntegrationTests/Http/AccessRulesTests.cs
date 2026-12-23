using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

[Collection(ApiCollection.Name)]
public class AccessRulesTests(ApiFactory factory)
{
    [Fact]
    public async Task Registration_makes_the_registrant_owner()
    {
        var company = await TestCompany.RegisterAsync(factory);

        Assert.Equal("owner", company.Owner.Role);
    }

    [Fact]
    public async Task Owner_passes_where_admin_passes()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var response = await company.Client.PostAsJsonAsync("tool-types",
            new CreateToolTypeDto($"type-{Guid.NewGuid():N}"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Worker_cannot_raise_own_role()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, client) = await company.AddUserAsync("worker");

        var response = await client.PutAsJsonAsync($"users/{worker.Id}",
            new UpdateUserDto(worker.FullName, worker.Email, await company.RoleIdAsync("admin")));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private sealed record RegisterWithRole(
        string FullName, string Email, string Password, Guid RoleId, string CompanyName);

    [Fact]
    public async Task Registration_ignores_a_role_sent_by_the_client()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var id = Guid.NewGuid().ToString("N");

        var auth = await (await factory.CreateClient().PostAsJsonAsync("auth/register", new RegisterWithRole(
                "Self", $"self-{id}@itest.local", TestCompany.Password,
                await company.RoleIdAsync("worker"), $"co-{id}")))
            .ReadAsync<AuthenticationResponseDto>();

        Assert.Equal("owner", auth.Role);
    }

    [Fact]
    public async Task Owner_adds_admins_and_admin_adds_only_workers()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");

        var secondAdmin = await admin.PostAsJsonAsync("users", await NewUser(company, "admin"));
        var worker = await admin.PostAsJsonAsync("users", await NewUser(company, "worker"));
        var secondOwner = await company.Client.PostAsJsonAsync("users", await NewUser(company, "owner"));

        Assert.Equal(HttpStatusCode.Forbidden, secondAdmin.StatusCode);
        Assert.Equal(HttpStatusCode.Created, worker.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, secondOwner.StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_touch_the_owner_or_another_admin()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, admin) = await company.AddUserAsync("admin");
        var (other, _) = await company.AddUserAsync("admin");
        var owner = company.Owner;

        foreach (var id in new[] { owner.Id, other.Id })
        {
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.DeleteAsync($"users/{id}")).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden,
                (await admin.PatchAsync($"users/{id}/deactivate", null)).StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, (await admin.PutAsJsonAsync($"users/{id}",
                new UpdateUserDto("Changed", $"changed-{id:N}@itest.local"))).StatusCode);
        }
    }

    [Fact]
    public async Task Nobody_changes_own_role_but_profile_can_be_edited()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (admin, client) = await company.AddUserAsync("admin");

        var demoted = await client.PutAsJsonAsync($"users/{admin.Id}",
            new UpdateUserDto(admin.FullName, admin.Email, await company.RoleIdAsync("worker")));
        var renamed = await client.PutAsJsonAsync($"users/{admin.Id}",
            new UpdateUserDto("New name", admin.Email));
        var ownerDeletesSelf = await company.Client.DeleteAsync($"users/{company.Owner.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, demoted.StatusCode);
        Assert.Equal(admin.RoleId, (await renamed.ReadAsync<UserDto>()).RoleId);
        Assert.Equal(HttpStatusCode.Forbidden, ownerDeletesSelf.StatusCode);
    }

    [Fact]
    public async Task Only_the_app_developer_edits_system_dictionaries_and_sees_no_company_data()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var developer = await company.LoginAsync(ApiFactory.AppDeveloperEmail);

        var byOwner = await company.Client.PostAsJsonAsync("roles", new CreateRoleDto("manager"));
        var statusByOwner = await company.Client.PostAsJsonAsync("tool-statuses",
            new CreateToolStatusDto($"status-{Guid.NewGuid():N}"));
        var deleteSystemRole = await developer.DeleteAsync($"roles/{await company.RoleIdAsync("worker")}");
        // Рішення 2 (2026-12-11): розробнику застосунку дані компаній закриті повністю — 403, а не
        // «лише своя службова компанія» (раніше тут перевірялося, що в списку лише він сам).
        var users = await developer.GetAsync("users");
        var foreignUser = await developer.GetAsync($"users/{company.Owner.Id}");
        var assignDeveloper = await company.Client.PostAsJsonAsync("users",
            await NewUser(company, "appdeveloper", developer));

        Assert.Equal(HttpStatusCode.Forbidden, byOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, statusByOwner.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, deleteSystemRole.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, foreignUser.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, assignDeveloper.StatusCode);
    }

    [Theory]
    [InlineData("fleet-stats")]
    [InlineData("vehicle-maintenance")]
    public async Task Company_costs_are_for_the_administration_only(string route)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");

        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync(route)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await company.Client.GetAsync(route)).StatusCode);
    }

    [Fact]
    public async Task A_demoted_admin_loses_the_rights_with_the_next_request()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (admin, client) = await company.AddUserAsync("admin");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("fleet-stats")).StatusCode);

        (await company.Client.PutAsJsonAsync($"users/{admin.Id}", new UpdateUserDto(admin.FullName, admin.Email,
            await company.RoleIdAsync("worker")))).EnsureSuccessStatusCode();

        // 401, а не 403: клієнт оновить токен і далі працюватиме вже працівником.
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("fleet-stats")).StatusCode);
        var fresh = await company.LoginAsync(admin.Email!);
        Assert.Equal(HttpStatusCode.Forbidden, (await fresh.GetAsync("fleet-stats")).StatusCode);
    }

    [Theory]
    [InlineData(255, "Aa1", 69, HttpStatusCode.Created)]
    [InlineData(255, "Aa1", 70, HttpStatusCode.BadRequest)]
    [InlineData(256, "Aa1", 5, HttpStatusCode.BadRequest)]
    public async Task Registration_limits_the_name_and_the_password(int name, string start, int tail, HttpStatusCode expected)
    {
        var response = await factory.CreateClient().PostAsJsonAsync("auth/register", new RegisterDto("Owner",
            $"{Guid.NewGuid():N}@itest.local", start + new string('x', tail),
            CompanyName: $"{Guid.NewGuid():N}".PadRight(name, 'n')));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Replaced_maintenance_is_no_longer_due()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        async Task<Guid> First(string list) =>
            (await (await client.GetAsync(list)).ReadAsync<List<System.Text.Json.JsonElement>>())[0].GetProperty("id").GetGuid();
        var vehicle = (await (await client.PostAsJsonAsync("vehicles", new CreateVehicleDto(
            await First("vehicle-categories"), await First("vehicle-statuses"), null, null,
            $"T{Guid.NewGuid():N}"[..10], null, 2020, 100m))).ReadAsync<VehicleDto>()).Id;
        async Task<int> DueAfterAsync(int doneDaysAgo, int nextInDays)
        {
            (await client.PostAsJsonAsync("vehicle-maintenance", new CreateVehicleMaintenanceDto(vehicle,
                Domain.Models.Vehicles.VehicleMaintenanceKind.Scheduled, DateTime.UtcNow.AddDays(-doneDaysAgo), 10m, null,
                null, DateTime.UtcNow.AddDays(nextInDays), null))).EnsureSuccessStatusCode();
            return (await (await client.GetAsync("fleet-stats")).ReadAsync<VehicleFleetStatsDto>()).MaintenanceDueSoon;
        }

        Assert.Equal(1, await DueAfterAsync(200, -10));
        Assert.Equal(0, await DueAfterAsync(1, 180));
    }

    [Fact]
    public async Task A_taken_company_name_is_a_clear_refusal()
    {
        var name = $"co-{Guid.NewGuid():N}";
        Task<HttpResponseMessage> RegisterAsync() => factory.CreateClient().PostAsJsonAsync("auth/register",
            new RegisterDto("Owner", $"{Guid.NewGuid():N}@itest.local", TestCompany.Password, CompanyName: name));

        (await RegisterAsync()).EnsureSuccessStatusCode();
        var second = await RegisterAsync();

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Contains("company_name_taken", await second.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_location_cannot_take_another_companys_type()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var other = await TestCompany.RegisterAsync(factory);
        async Task<LocationTypeDto> TypeAsync(TestCompany of) => await (await of.Client.PostAsJsonAsync("location-types",
            new { title = $"t-{Guid.NewGuid():N}" })).ReadAsync<LocationTypeDto>();
        var own = await TypeAsync(company);
        var location = await (await company.Client.PostAsJsonAsync("locations",
            new CreateLocationDto($"loc-{Guid.NewGuid():N}", own.Id, null, 50, 30))).ReadAsync<LocationDto>();

        foreach (var type in new[] { (await TypeAsync(other)).Id, Guid.NewGuid() })
        {
            var response = await company.Client.PutAsJsonAsync($"locations/{location.Id}",
                new { name = location.Name, locationTypeId = type, latitude = 50, longitude = 30 });
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        }
    }

    private sealed record Profile(string FullName, string Email);

    [Fact]
    public async Task Profile_shows_the_current_name()
    {
        var company = await TestCompany.RegisterAsync(factory);
        (await company.Client.PutAsJsonAsync($"users/{company.Owner.Id}",
            new UpdateUserDto("Renamed owner", company.Owner.Email))).EnsureSuccessStatusCode();

        var profile = await (await company.Client.GetAsync("auth/profile")).ReadAsync<Profile>();

        Assert.Equal("Renamed owner", profile.FullName);
    }

    private static async Task<CreateUserDto> NewUser(TestCompany company, string role, HttpClient? roles = null)
    {
        var id = Guid.NewGuid().ToString("N");
        var roleId = roles is null
            ? await company.RoleIdAsync(role)
            : (await (await roles.GetAsync("roles")).ReadAsync<List<RoleDto>>()).Single(r => r.Title == role).Id;
        return new CreateUserDto($"{role} {id}", $"u{id[..20]}", roleId, $"{id}@itest.local");
    }
}
