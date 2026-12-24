using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Межі працівника всередині своєї компанії: чужі фото, зчіпки, координати й новий пароль.</summary>
[Collection(ApiCollection.Name)]
public class WorkerBoundariesTests(ApiFactory factory)
{
    private static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Titled(Guid Id, string Title);

    private static async Task<List<Titled>> TitledAsync(HttpClient client, string route) =>
        await (await client.GetAsync(route)).ReadAsync<List<Titled>>();

    private static async Task<Guid> LocationAsync(HttpClient admin) =>
        (await (await admin.PostAsJsonAsync("locations", new CreateLocationDto($"loc-{Guid.NewGuid():N}",
            (await TitledAsync(admin, "location-types"))[0].Id, null, 50, 30))).ReadAsync<LocationDto>()).Id;

    private static MultipartFormDataContent Form(byte[] bytes, string type, string name, params (string, string)[] fields)
    {
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(type);
        var form = new MultipartFormDataContent { { file, "File", name } };
        foreach (var (key, value) in fields) form.Add(new StringContent(value), key);
        return form;
    }

    private static Task<HttpResponseMessage> AddPhotoAsync(HttpClient client, Guid session) =>
        client.PostAsync("photos-for-detection", Form(Png, "image/png", "a.png", ("PhotoSessionId", $"{session}")));

    private static async Task<Guid> SessionAsync(HttpClient client)
    {
        var action = (await (await client.GetAsync("action-types")).ReadAsync<List<ActionTypeDto>>()).First().Id;
        return (await (await client.PostAsJsonAsync("photo-sessions", new CreatePhotoSessionDto(50.45, 30.52, action)))
            .ReadAsync<PhotoSessionDto>()).Id;
    }

    [Fact]
    public async Task A_coworkers_photo_session_does_not_exist_for_a_worker()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, owner) = await company.AddUserAsync("worker");
        var (_, other) = await company.AddUserAsync("worker");
        var session = await SessionAsync(owner);
        (await AddPhotoAsync(owner, session)).EnsureSuccessStatusCode();
        var type = (await TitledAsync(other, "tool-types"))[0].Id;
        var detected = new CreateDetectedToolDto(session, type, null, null, null, 0.9f, false);

        HttpResponseMessage[] refused =
        [
            await AddPhotoAsync(other, session),
            await other.GetAsync($"photos-for-detection/session/{session}/files"),
            await other.PostAsync($"photos-for-detection/detect/{session}?wait=0", null),
            await other.PostAsJsonAsync("detected-tools", detected),
            await other.PostAsJsonAsync("detected-tools/batch", new { items = new[] { detected } })
        ];

        Assert.All(refused, r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Equal(HttpStatusCode.OK,
            (await owner.GetAsync($"photos-for-detection/session/{session}/files")).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await company.Client.GetAsync($"photos-for-detection/session/{session}/files")).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await owner.PostAsJsonAsync("detected-tools", detected)).StatusCode);
    }

    [Fact]
    public async Task Photos_of_an_open_damage_report_stay_visible_to_the_next_taker()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var admin = company.Client;
        var (_, holder) = await company.AddUserAsync("worker");
        var (_, next) = await company.AddUserAsync("worker");
        var location = await LocationAsync(admin);
        var tool = (await (await admin.PostAsJsonAsync("tools", new CreateToolDto(
                (await TitledAsync(admin, "tool-types"))[0].Id, null, null,
                (await TitledAsync(admin, "tool-statuses")).Single(s => s.Title == "доступний").Id,
                $"sn-{Guid.NewGuid():N}"[..12], 1500m))).ReadAsync<ToolDto>()).Id;
        var photo = new SyncFileDto(SyncFile.Photo, "p.png", "image/png", Convert.ToBase64String(Png));
        SyncActionDto Act(string type, SyncActionData data) =>
            new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, [photo]);

        (await holder.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            Act(SyncActionTypes.ToolTake, new SyncActionData { ToolId = tool, LocationId = location }),
            Act(SyncActionTypes.DamageReport, new SyncActionData
                { ToolId = tool, Stage = "card", Severity = "partial", Description = "Тріснув корпус" })
        ]))).EnsureSuccessStatusCode();
        var report = Assert.Single((await (await next.PostAsJsonAsync("sync", new SyncRequestDto()))
            .ReadAsync<SyncResponseDto>()).Changed.DamageReports, r => r.ToolId == tool);

        Assert.Equal(HttpStatusCode.OK,
            (await next.GetAsync($"photos-for-detection/session/{report.PhotoSessionId}/files")).StatusCode);
        // Побачити фото можна, додати своє до чужого репорту — ні.
        Assert.Equal(HttpStatusCode.NotFound, (await AddPhotoAsync(next, report.PhotoSessionId!.Value)).StatusCode);
    }

    [Fact]
    public async Task Only_the_tractor_holder_or_an_admin_couples_vehicles()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var admin = company.Client;
        var (_, driverClient) = await company.AddUserAsync("worker");
        var (_, other) = await company.AddUserAsync("worker");
        var category = (await TitledAsync(admin, "vehicle-categories"))[0].Id;
        var status = (await TitledAsync(admin, "vehicle-statuses"))[0].Id;
        async Task<Guid> VehicleAsync() => (await (await admin.PostAsJsonAsync("vehicles", new CreateVehicleDto(
                category, status, null, null, $"T{Guid.NewGuid():N}"[..10], null, 2020, 100m)))
            .ReadAsync<VehicleDto>()).Id;
        var tractor = await VehicleAsync();
        var trailer = await VehicleAsync();
        var location = await LocationAsync(admin);
        var sides = new[] { "front", "back", "left", "right", "dashboard" }.Select(kind =>
            new SyncFileDto(kind, "p.png", "image/png", Convert.ToBase64String(Png))).ToList();
        var taken = await (await driverClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            new SyncActionDto(Guid.NewGuid(), SyncActionTypes.VehicleTake, DateTime.UtcNow, null,
                new SyncActionData { VehicleId = tractor, LocationId = location, Usage = 100 }, sides)
        ]))).ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", Assert.Single(taken.Results).Status);
        var pair = new CoupleVehiclesDto(tractor, trailer);

        var stranger = await other.PostAsJsonAsync("vehicle-couplings", pair);
        // Важливо, за ким саме тягач: причіп на його місці — вже чужа техніка.
        var reversed = await driverClient.PostAsJsonAsync("vehicle-couplings", new CoupleVehiclesDto(trailer, tractor));
        var coupled = await driverClient.PostAsJsonAsync("vehicle-couplings", pair);
        var id = (await coupled.ReadAsync<VehicleCouplingDto>()).Id;
        var strangerUncouples = await other.PatchAsync($"vehicle-couplings/{id}/uncouple", null);
        var uncoupled = await driverClient.PatchAsync($"vehicle-couplings/{id}/uncouple", null);
        var byAdmin = await admin.PostAsJsonAsync("vehicle-couplings", pair);

        Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, reversed.StatusCode);
        Assert.Equal(HttpStatusCode.Created, coupled.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, strangerUncouples.StatusCode);
        Assert.Equal(HttpStatusCode.OK, uncoupled.StatusCode);
        Assert.Equal(HttpStatusCode.Created, byAdmin.StatusCode);
    }

    [Fact]
    public async Task Coworkers_coordinates_are_visible_only_to_the_admin()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (tracked, trackedClient) = await company.AddUserAsync("worker");
        var (_, other) = await company.AddUserAsync("worker");
        using (var scope = factory.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Users.IgnoreQueryFilters()
                .Where(u => u.Id == new Domain.Models.Users.UserId(tracked.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(u => u.Latitude, 50.1).SetProperty(u => u.Longitude, 30.2));

        async Task<UserDto> SeenBy(HttpClient client) =>
            (await (await client.GetAsync("users")).ReadAsync<List<UserDto>>()).Single(u => u.Id == tracked.Id);

        var hidden = await SeenBy(other);
        Assert.Null(hidden.Latitude);
        Assert.Null(hidden.Longitude);
        Assert.Equal(50.1, (await SeenBy(trackedClient)).Latitude);
        Assert.Equal(30.2, (await SeenBy(company.Client)).Longitude);

        // Те саме в синхронізації телефона, звідки їх бере карта.
        async Task<SyncUserDto> SyncedTo(HttpClient client) =>
            (await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, []))).ReadAsync<SyncResponseDto>())
            .Changed.Users.Single(u => u.Id == tracked.Id);

        var synced = await SyncedTo(other);
        Assert.Null(synced.Latitude);
        Assert.Null(synced.Longitude);
        Assert.Equal(50.1, (await SyncedTo(trackedClient)).Latitude);
        Assert.Equal(30.2, (await SyncedTo(company.Client)).Longitude);
    }

    [Theory]
    [InlineData("qwerty", false)]
    [InlineData("qwerty1", false)]
    [InlineData("QWERTY1", false)]
    [InlineData("Aa12345", false)]
    [InlineData("Aa123456", true)]
    public async Task A_new_password_follows_the_registration_rule(string password, bool accepted)
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, client) = await company.AddUserAsync("worker");

        var response = await client.PatchAsJsonAsync($"users/{worker.Id}/change-password",
            new ChangePasswordDto(TestCompany.Password, password));

        Assert.Equal(accepted, response.IsSuccessStatusCode);
        if (!accepted) Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_old_short_password_still_signs_in_but_a_new_company_needs_eight_characters()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, _) = await company.AddUserAsync("worker");
        using (var scope = factory.Services.CreateScope())
        {
            scope.ServiceProvider.GetRequiredService<Application.Common.Interfaces.ITenantControl>().DisableIsolation();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var id = new Domain.Models.Users.UserId(worker.Id);
            (await db.Users.FirstAsync(u => u.Id == id)).ChangePassword("Old123");
            await db.SaveChangesAsync();
        }

        var client = await company.LoginAsync(worker.Email!, "Old123");
        var shortOne = await factory.CreateClient().PostAsJsonAsync("auth/register",
            new
            {
                fullName = "Новий Власник компанії",
                companyName = "Нова",
                email = $"{Guid.NewGuid():N}@itest.local",
                password = "Aa12345"
            });

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("auth/profile")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, shortOne.StatusCode);
    }

    [Fact]
    public async Task The_model_written_by_hand_is_kept()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var session = await SessionAsync(client);
        var item = new
        {
            photoSessionId = session,
            toolTypeId = (await TitledAsync(client, "tool-types"))[0].Id,
            confidence = 1,
            redFlagged = false,
            modelText = "GSB 18V-55"
        };

        var one = await (await client.PostAsJsonAsync("detected-tools", item)).ReadAsync<DetectedToolDto>();
        var batch = await (await client.PostAsJsonAsync("detected-tools/batch", new { items = new[] { item } }))
            .ReadAsync<List<DetectedToolDto>>();

        Assert.Equal("GSB 18V-55", one.ModelText);
        Assert.Equal("GSB 18V-55", Assert.Single(batch).ModelText);
    }

    [Fact]
    public async Task One_session_holds_a_limited_number_of_photos()
    {
        var client = (await TestCompany.RegisterAsync(factory)).Client;
        var session = await SessionAsync(client);
        for (var i = 0; i < 20; i++) (await AddPhotoAsync(client, session)).EnsureSuccessStatusCode();

        var extra = await AddPhotoAsync(client, session);

        Assert.Equal(HttpStatusCode.BadRequest, extra.StatusCode);
        Assert.Contains("too_many_session_photos", await extra.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task A_fuel_receipt_must_be_a_real_photo()
    {
        var company = await TestCompany.RegisterAsync(factory);

        var response = await company.Client.PostAsync("fuel-logs", Form("<html>"u8.ToArray(), "image/png", "r.png",
            ("VehicleId", $"{Guid.NewGuid()}"), ("UserId", $"{company.Owner.Id}"), ("FuelKind", "Diesel"),
            ("Liters", "10"), ("Amount", "500"), ("FueledAt", DateTime.UtcNow.ToString("O"))));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("file_not_image", await response.Content.ReadAsStringAsync());
    }
}
