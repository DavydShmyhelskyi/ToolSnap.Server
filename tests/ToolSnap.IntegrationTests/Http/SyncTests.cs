using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Синхронізація телефона: черга дій і лише зміни у відповідь.</summary>
[Collection(ApiCollection.Name)]
public class SyncTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Id(Guid id);

    private sealed record Site(TestCompany Company, Guid Location, Guid Tool);

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    private sealed record Titled(Guid Id, string Title);

    private async Task<Site> NewSiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var client = company.Client;
        var location = (await (await client.PostAsJsonAsync("locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(client, "location-types", "склад"), null, 50, 30)))
            .ReadAsync<LocationDto>()).Id;
        return new Site(company, location, await NewToolAsync(company));
    }

    private static async Task<Guid> NewToolAsync(TestCompany company)
    {
        var client = company.Client;
        return (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m)))
            .ReadAsync<ToolDto>()).Id;
    }

    private static async Task<SyncResponseDto> SyncAsync(
        HttpClient client, long? cursor = null, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(cursor, actions)))
            .ReadAsync<SyncResponseDto>();

    private static SyncActionDto Action(
        string type, SyncActionData data, Guid? dependsOn = null, DateTime? at = null, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, at ?? DateTime.UtcNow, dependsOn, data, files);

    private static SyncFileDto File(string kind) =>
        new(kind, "photo.png", "image/png", Convert.ToBase64String(Pixel));

    private static SyncFileDto[] Sides() =>
        [File("front"), File("back"), File("left"), File("right"), File("dashboard")];

    private static SyncActionDto Take(Site site, Guid? tool = null) => Action(
        SyncActionTypes.ToolTake, new SyncActionData { ToolId = tool ?? site.Tool, LocationId = site.Location },
        files: File(SyncFile.Photo));

    private static SyncActionDto Return(Site site) => Action(
        SyncActionTypes.ToolReturn, new SyncActionData { ToolId = site.Tool, LocationId = site.Location },
        files: File(SyncFile.Photo));

    [Fact]
    public async Task The_first_sync_brings_everything_and_the_next_ones_only_changes()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;

        var first = await SyncAsync(client);
        var nothing = await SyncAsync(client, first.Cursor);
        var second = await NewToolAsync(site.Company);
        var added = await SyncAsync(client, nothing.Cursor);
        (await client.DeleteAsync($"tools/{second}")).EnsureSuccessStatusCode();
        var removed = await SyncAsync(client, added.Cursor);

        Assert.True(first.Full);
        Assert.Contains(first.Changed.Tools, t => t.Id == site.Tool && t.HolderId is null);
        Assert.Contains(first.Changed.Locations, l => l.Id == site.Location);
        Assert.Contains(first.Changed.Users, u => u.Id == site.Company.Owner.Id);
        Assert.NotEmpty(first.Changed.ToolTypes);

        Assert.False(nothing.Full);
        Assert.Empty(nothing.Changed.Tools);
        Assert.Empty(nothing.Changed.Users);
        Assert.Empty(nothing.Changed.ToolTypes);

        Assert.Equal(second, Assert.Single(added.Changed.Tools).Id);
        Assert.Contains(second, removed.Deleted["tools"]);
    }

    [Fact]
    public async Task An_action_sent_twice_is_done_once_and_keeps_the_phone_time()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;
        var cursor = (await SyncAsync(client)).Cursor;
        var hourAgo = DateTime.UtcNow.AddHours(-1);
        var take = Take(site) with { OccurredAt = hourAgo };

        var first = await SyncAsync(client, cursor, take);
        var again = await SyncAsync(client, first.Cursor, take);

        Assert.Equal("applied", Assert.Single(first.Results).Status);
        Assert.Equal("applied", Assert.Single(again.Results).Status);
        Assert.Equal(site.Company.Owner.Id, Assert.Single(first.Changed.Tools).HolderId);
        var assignment = Assert.Single((await SyncAsync(client)).Changed.Assignments);
        Assert.Equal(hourAgo, assignment.TakenAt, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task The_second_taker_is_told_who_was_first_and_the_admin_sees_it()
    {
        var site = await NewSiteAsync();
        var (_, first) = await site.Company.AddUserAsync("worker");
        var (secondUser, second) = await site.Company.AddUserAsync("worker");
        await SyncAsync(first, actions: Take(site));

        var take = Take(site) with { Files = [File(SyncFile.Photo)] };
        var back = Return(site) with { DependsOn = take.Id };
        var response = await SyncAsync(second, actions: [take, back]);

        Assert.All(response.Results, r => Assert.Equal("rejected", r.Status));
        var lost = response.Results[0];
        Assert.Equal("Інструмент уже взято.", lost.Error);
        Assert.StartsWith("worker ", lost.HolderName);
        Assert.NotNull(lost.HolderSince);

        var problems = await (await site.Company.Client.GetAsync("sync/problems"))
            .ReadAsync<List<SyncProblemDto>>();
        Assert.Equal(2, problems.Count);
        Assert.All(problems, p => Assert.Equal(secondUser.Id, p.UserId));
        var withPhoto = problems.Single(p => p.Id == take.Id);
        Assert.True(withPhoto.HasFile);
        Assert.StartsWith("Взяти інструмент: sn-", withPhoto.Summary);
        Assert.Equal(Pixel, await site.Company.Client.GetByteArrayAsync($"sync/problems/{take.Id}/file"));

        (await site.Company.Client.PatchAsync($"sync/problems/{take.Id}/resolve", null)).EnsureSuccessStatusCode();
        Assert.Single(await (await site.Company.Client.GetAsync("sync/problems"))
            .ReadAsync<List<SyncProblemDto>>());
        Assert.Equal(HttpStatusCode.Forbidden, (await first.GetAsync("sync/problems")).StatusCode);

        // Чужа компанія ні проблем, ні файлу не бачить і нічого з ними не зробить.
        var stranger = (await TestCompany.RegisterAsync(factory)).Client;
        Assert.Empty(await (await stranger.GetAsync("sync/problems")).ReadAsync<List<SyncProblemDto>>());
        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"sync/problems/{take.Id}/file")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await stranger.PatchAsync($"sync/problems/{back.Id}/resolve", null)).StatusCode);
        var stolen = await SyncAsync(stranger, actions: take);
        Assert.Equal("Дію з таким ключем уже надіслано.", Assert.Single(stolen.Results).Error);
    }

    [Fact]
    public async Task A_worker_cannot_return_someone_elses_tool_or_take_a_foreign_one()
    {
        var site = await NewSiteAsync();
        var foreign = await NewSiteAsync();
        var (_, holder) = await site.Company.AddUserAsync("worker");
        var (_, other) = await site.Company.AddUserAsync("worker");
        await SyncAsync(holder, actions: Take(site));

        var response = await SyncAsync(other, actions: [Return(site), Take(site, foreign.Tool)]);

        Assert.All(response.Results, r => Assert.Equal("rejected", r.Status));
        var untouched = (await SyncAsync(foreign.Company.Client)).Changed.Tools.Single(t => t.Id == foreign.Tool);
        Assert.Null(untouched.HolderId);
        Assert.DoesNotContain((await SyncAsync(other)).Changed.Tools, t => t.Id == foreign.Tool);
    }

    [Fact]
    public async Task Changes_of_one_company_do_not_reach_another()
    {
        var site = await NewSiteAsync();
        var other = await TestCompany.RegisterAsync(factory);
        var cursor = (await SyncAsync(other.Client)).Cursor;

        await SyncAsync(site.Company.Client, actions: Take(site));
        var seen = await SyncAsync(other.Client, cursor);

        Assert.Empty(seen.Changed.Tools);
        Assert.Empty(seen.Changed.Assignments);
        Assert.Empty(seen.Deleted);
    }

    [Fact]
    public async Task A_damaged_return_keeps_the_photo_and_waits_for_the_admin()
    {
        var site = await NewSiteAsync();
        var (worker, client) = await site.Company.AddUserAsync("worker");
        var take = Take(site);
        var broken = Action(SyncActionTypes.ToolReturn, new SyncActionData
        {
            ToolId = site.Tool,
            LocationId = site.Location,
            Damaged = true,
            DamageNote = "Тріснув корпус"
        }, take.Id, files: [File(SyncFile.Damage), File(SyncFile.Photo)]);

        var response = await SyncAsync(client, actions: [take, broken]);

        Assert.All(response.Results, r => Assert.Equal("applied", r.Status));
        var assignment = Assert.Single(response.Changed.Assignments);
        Assert.True(assignment.IsDamaged);
        Assert.NotNull(assignment.DamagePhotoFileId);
        var liability = Assert.Single(await (await site.Company.Client
                .GetAsync($"tool-valuations/liabilities/worker/{worker.Id}"))
            .ReadAsync<List<ToolLiabilityDto>>());
        Assert.Equal("DamageReported", liability.Status);
    }

    [Fact]
    public async Task A_transfer_made_offline_can_be_cancelled_or_accepted()
    {
        var site = await NewSiteAsync();
        var (_, giver) = await site.Company.AddUserAsync("worker");
        var (receiver, taker) = await site.Company.AddUserAsync("worker");

        var take = Take(site);
        var offer = Action(SyncActionTypes.ToolTransfer,
            new SyncActionData { ToolId = site.Tool, ToUserId = receiver.Id }, take.Id);
        var cancel = Action(SyncActionTypes.TransferCancel, new SyncActionData(), offer.Id);
        var again = Action(SyncActionTypes.ToolTransfer,
            new SyncActionData { ToolId = site.Tool, ToUserId = receiver.Id });
        var sent = await SyncAsync(giver, actions: [take, offer, cancel, again]);

        Assert.All(sent.Results, r => Assert.Equal("applied", r.Status));
        var pending = (await SyncAsync(taker)).Changed.Transfers.Single(t => t.Status == "Pending");
        var accepted = await SyncAsync(taker, actions: Action(
            SyncActionTypes.TransferAccept, new SyncActionData { TransferId = pending.Id },
            files: File(SyncFile.Photo)));
        var late = await SyncAsync(taker, actions: Action(
            SyncActionTypes.TransferReject, new SyncActionData { TransferId = pending.Id }));

        Assert.Equal("applied", Assert.Single(accepted.Results).Status);
        Assert.Equal(receiver.Id, accepted.Changed.Tools.Single(t => t.Id == site.Tool).HolderId);
        Assert.Equal("Передачу вже опрацьовано або скасовано.", Assert.Single(late.Results).Error);
    }

    private static async Task<Guid> NewVehicleAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("vehicles", new CreateVehicleDto(
                (await (await client.GetAsync("vehicle-categories")).ReadAsync<List<Titled>>())[0].Id,
                (await (await client.GetAsync("vehicle-statuses")).ReadAsync<List<Titled>>())[0].Id,
                null, null, $"T{Guid.NewGuid():N}"[..10], null, 2020, 100m)))
            .ReadAsync<VehicleDto>()).Id;

    [Fact]
    public async Task Vehicle_return_and_accept_at_once_leave_one_consistent_result()
    {
        for (var i = 0; i < 4; i++)
        {
            var site = await NewSiteAsync();
            var vehicle = await NewVehicleAsync(site.Company.Client);
            var (_, giver) = await site.Company.AddUserAsync("worker");
            var (taker, takerPhone) = await site.Company.AddUserAsync("worker");
            var data = new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 100 };
            Assert.All((await SyncAsync(giver, actions:
            [
                Action(SyncActionTypes.VehicleTake, data, files: Sides()),
                Action(SyncActionTypes.VehicleTransfer, new SyncActionData { VehicleId = vehicle, ToUserId = taker.Id })
            ])).Results, r => Assert.Equal("applied", r.Status));
            var transfer = Assert.Single((await SyncAsync(takerPhone)).Changed.VehicleTransfers).Id;

            var answers = await Task.WhenAll(
                SyncAsync(giver, actions: [Action(SyncActionTypes.VehicleReturn, data, files: Sides())]),
                SyncAsync(takerPhone, actions: [Action(SyncActionTypes.VehicleTransferAccept,
                    new SyncActionData { TransferId = transfer, Usage = 100 }, files: Sides())]));

            var (returned, accepted) = (answers[0].Results.Single().Status, answers[1].Results.Single().Status);
            Assert.NotEqual(returned, accepted);
            Assert.Equal(accepted == "applied" ? taker.Id : null,
                (await SyncAsync(site.Company.Client)).Changed.Vehicles.Single(v => v.Id == vehicle).HolderId);
        }
    }

    [Fact]
    public async Task A_return_is_never_earlier_than_the_issue()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;

        var response = await SyncAsync(client, actions:
            [Take(site), Return(site) with { OccurredAt = DateTime.UtcNow.AddHours(-3) }]);

        Assert.All(response.Results, r => Assert.Equal("applied", r.Status));
        var assignment = Assert.Single(response.Changed.Assignments);
        Assert.True(assignment.ReturnedAt >= assignment.TakenAt);
    }

    [Fact]
    public async Task A_vehicle_is_taken_fuelled_and_returned_in_one_batch()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;
        var category = (await (await client.GetAsync("vehicle-categories")).ReadAsync<List<Titled>>())[0].Id;
        var status = (await (await client.GetAsync("vehicle-statuses")).ReadAsync<List<Titled>>())[0].Id;
        var vehicle = (await (await client.PostAsJsonAsync("vehicles", new CreateVehicleDto(
            category, status, null, null, $"AA{Random.Shared.Next(1000, 9999)}KK", null, 2020, 100m)))
            .ReadAsync<VehicleDto>()).Id;

        var take = Action(SyncActionTypes.VehicleTake,
            new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 100 },
            files: Sides());
        var fuel = Action(SyncActionTypes.FuelAdd,
            new SyncActionData { VehicleId = vehicle, FuelKind = "Diesel", Liters = 40, Amount = 2100 },
            take.Id, files: File(SyncFile.Receipt));
        var back = Action(SyncActionTypes.VehicleReturn,
            new SyncActionData { VehicleId = vehicle, LocationId = site.Location, Usage = 150 }, take.Id,
            files: Sides());
        var response = await SyncAsync(client, actions: [take, fuel, back]);

        Assert.All(response.Results, r => Assert.Equal("applied", r.Status));
        Assert.Null(response.Changed.Vehicles.Single(v => v.Id == vehicle).HolderId);
        Assert.Equal("Pending", Assert.Single(response.Changed.FuelLogs).Status);
        Assert.NotNull(Assert.Single(response.Changed.VehicleAssignments).ReturnedAt);
    }

    [Theory]
    [InlineData("99")]
    [InlineData("-5")]
    [InlineData("petrol,adblue")]
    public async Task An_unknown_fuel_kind_is_refused(string kind)
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;
        var vehicle = await NewVehicleAsync(client);

        var response = await SyncAsync(client, actions: Action(SyncActionTypes.FuelAdd,
            new SyncActionData { VehicleId = vehicle, FuelKind = kind, Liters = 40, Amount = 2100 },
            files: File(SyncFile.Receipt)));

        Assert.Equal("rejected", Assert.Single(response.Results).Status);
        Assert.Empty(response.Changed.FuelLogs);
    }

    /// <summary>Файли на диску, про які база не знає.</summary>
    private async Task<HashSet<string>> OrphansAsync()
    {
        using var scope = factory.Services.CreateScope();
        var known = await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Files.IgnoreQueryFilters()
            .Select(f => f.StorageKey).ToListAsync();
        return Directory.EnumerateFiles("uploads", "*", SearchOption.AllDirectories)
            .Select(f => Path.GetRelativePath("uploads", f).Replace('\\', '/')).Except(known).ToHashSet();
    }

    [Fact]
    public async Task A_refused_action_leaves_only_the_photo_the_administrator_sees()
    {
        var site = await NewSiteAsync();
        var before = await OrphansAsync();

        var response = await SyncAsync(site.Company.Client, actions: Action(SyncActionTypes.TransferAccept,
            new SyncActionData { TransferId = Guid.NewGuid() }, files: [File(SyncFile.Photo), File("damage")]));

        Assert.Equal("rejected", Assert.Single(response.Results).Status);
        Assert.Empty((await OrphansAsync()).Except(before));
        Assert.True(Assert.Single(await (await site.Company.Client.GetAsync("sync/problems"))
            .ReadAsync<List<SyncProblemDto>>()).HasFile);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("дуже довга назва")]
    public async Task An_unusual_file_name_does_not_hold_the_queue(string? name)
    {
        var site = await NewSiteAsync();
        if (name is not null) name = string.Concat(Enumerable.Repeat(name, 50)) + ".png";

        var response = await SyncAsync(site.Company.Client, actions: Action(SyncActionTypes.ToolTake,
            new SyncActionData { ToolId = site.Tool, LocationId = site.Location },
            files: File(SyncFile.Photo) with { Name = name! }));

        Assert.Equal("applied", Assert.Single(response.Results).Status);
    }

    [Fact]
    public async Task One_broken_action_does_not_stop_the_review_of_the_others()
    {
        var site = await NewSiteAsync();
        var (worker, _) = await site.Company.AddUserAsync("worker");
        var auth = await (await factory.CreateClient().PostAsJsonAsync("auth/login",
                new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password))).ReadAsync<AuthenticationResponseDto>();
        (await site.Company.Client.PatchAsync($"users/{worker.Id}/deactivate", null)).EnsureSuccessStatusCode();

        SyncActionDto[] queue = [Take(site), Action("tool\0take", new SyncActionData(), files: File(SyncFile.Photo)), Take(site)];

        // Диск не приймає файлів: відповідь «прийнято» стерла б чергу на телефоні.
        await using var broken = factory.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
            s.AddScoped<Application.Common.Interfaces.IFileStorage, FullDisk>()));
        await Assert.ThrowsAsync<IOException>(() => broken.CreateClient().PostAsJsonAsync("sync/review",
            new SyncReviewRequestDto(auth.RefreshToken!, queue)));

        var review = await factory.CreateClient().PostAsJsonAsync("sync/review", new SyncReviewRequestDto(auth.RefreshToken!, queue));

        Assert.Equal(HttpStatusCode.NoContent, review.StatusCode);
        Assert.Equal(2, (await (await site.Company.Client.GetAsync("sync/problems"))
            .ReadAsync<List<SyncProblemDto>>()).Count);
        // Від зіпсованої дії не лишилося ні файла, ні рядка про нього.
        using var scope = factory.Services.CreateScope();
        Assert.False(await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Files.IgnoreQueryFilters()
            .AnyAsync(f => f.StorageKey.StartsWith($"sync-problems/{queue[1].Id}")));
    }

    private sealed class FullDisk : Application.Common.Interfaces.IFileStorage
    {
        private sealed class Nothing : Application.Common.Interfaces.IUploads
        {
            public void Keep() { }
            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }

        public Task<LanguageExt.Unit> UploadAsync(Stream stream, string path, CancellationToken ct) => throw new IOException("Диск повний.");
        public Task<LanguageExt.Unit> DeleteAsync(string path, CancellationToken ct) => Task.FromResult(LanguageExt.Unit.Default);
        public Task<byte[]> ReadAsync(string path, CancellationToken ct) => throw new FileNotFoundException();
        public Application.Common.Interfaces.IUploads Track() => new Nothing();
    }

    [Fact]
    public async Task A_tool_is_not_handed_to_a_person_who_no_longer_works()
    {
        var site = await NewSiteAsync();
        var (gone, _) = await site.Company.AddUserAsync("worker");
        (await site.Company.Client.PatchAsync($"users/{gone.Id}/deactivate", null)).EnsureSuccessStatusCode();
        await SyncAsync(site.Company.Client, actions: Take(site));

        var answer = await site.Company.Client.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(site.Company.Owner.Id, gone.Id, site.Tool));

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task Unsent_actions_of_a_disabled_device_go_to_review_and_are_not_done()
    {
        var site = await NewSiteAsync();
        var (worker, _) = await site.Company.AddUserAsync("worker");
        var auth = await (await factory.CreateClient().PostAsJsonAsync("auth/login",
                new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password)))
            .ReadAsync<AuthenticationResponseDto>();
        var phone = factory.CreateClient();
        phone.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);

        (await site.Company.Client.PatchAsync($"users/{worker.Id}/deactivate", null)).EnsureSuccessStatusCode();
        var take = Take(site);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await phone.PostAsJsonAsync("sync", new SyncRequestDto(null, [take]))).StatusCode);

        var anonymous = factory.CreateClient();
        var guess = await anonymous.PostAsJsonAsync("sync/review", new SyncReviewRequestDto("wrong", [take]));
        var review = await anonymous.PostAsJsonAsync("sync/review",
            new SyncReviewRequestDto(auth.RefreshToken!, [take]));

        Assert.Equal(HttpStatusCode.Unauthorized, guess.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, review.StatusCode);
        var problem = Assert.Single(await (await site.Company.Client.GetAsync("sync/problems"))
            .ReadAsync<List<SyncProblemDto>>());
        Assert.Equal("review", problem.Status);
        var tool = (await SyncAsync(site.Company.Client)).Changed.Tools.Single(t => t.Id == site.Tool);
        Assert.Null(tool.HolderId);
    }

    [Fact]
    public async Task Review_is_only_for_a_recently_closed_session_and_is_limited()
    {
        var site = await NewSiteAsync();
        var (worker, _) = await site.Company.AddUserAsync("worker");
        var auth = await (await factory.CreateClient().PostAsJsonAsync("auth/login",
                new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password)))
            .ReadAsync<AuthenticationResponseDto>();
        var id = new Domain.Models.Users.UserId(worker.Id);
        Task<HttpResponseMessage> SendAsync(int count) => factory.CreateClient().PostAsJsonAsync("sync/review",
            new SyncReviewRequestDto(auth.RefreshToken!, Enumerable.Range(0, count)
                .Select(_ => Action(SyncActionTypes.BreakStart, new SyncActionData(), files: File(SyncFile.Photo))).ToList()));

        var alive = await SendAsync(1);
        (await site.Company.Client.PatchAsync($"users/{worker.Id}/deactivate", null)).EnsureSuccessStatusCode();
        for (var i = 0; i < 5; i++) (await SendAsync(45)).EnsureSuccessStatusCode();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var stored = await db.SyncActions.IgnoreQueryFilters().Where(a => a.UserId == id)
            .Select(a => a.FileId != null).ToListAsync();
        var longAgo = DateTime.UtcNow.AddDays(-100);
        await db.UserSessions.Where(s => s.UserId == id)
            .ExecuteUpdateAsync(set => set.SetProperty(s => s.RevokedAt, longAgo));
        var late = await SendAsync(1);

        Assert.Equal(HttpStatusCode.Unauthorized, alive.StatusCode);
        // Слід лишається від кожної дії, а фото — лише від перших двохсот.
        Assert.Equal((225, 200), (stored.Count, stored.Count(hasFile => hasFile)));
        Assert.Equal(HttpStatusCode.Unauthorized, late.StatusCode);
    }

    [Fact]
    public async Task Return_and_accept_at_once_leave_one_consistent_result()
    {
        for (var i = 0; i < 4; i++)
        {
            var site = await NewSiteAsync();
            var (_, giver) = await site.Company.AddUserAsync("worker");
            var (taker, takerPhone) = await site.Company.AddUserAsync("worker");
            var offer = Action(SyncActionTypes.ToolTransfer, new SyncActionData { ToolId = site.Tool, ToUserId = taker.Id });
            Assert.All((await SyncAsync(giver, actions: [Take(site), offer])).Results, r => Assert.Equal("applied", r.Status));
            var transfer = Assert.Single((await SyncAsync(takerPhone)).Changed.Transfers).Id;

            var answers = await Task.WhenAll(
                SyncAsync(giver, actions: [Return(site)]),
                SyncAsync(takerPhone, actions: [Action(SyncActionTypes.TransferAccept,
                    new SyncActionData { TransferId = transfer }, files: File(SyncFile.Photo))]));

            var (returned, accepted) = (answers[0].Results.Single().Status, answers[1].Results.Single().Status);
            Assert.NotEqual(returned, accepted);
            var holder = (await SyncAsync(site.Company.Client)).Changed.Tools.Single(t => t.Id == site.Tool).HolderId;
            Assert.Equal(accepted == "applied" ? taker.Id : null, holder);
        }
    }

    [Fact]
    public async Task A_cursor_from_another_database_gets_everything()
    {
        var site = await NewSiteAsync();
        var cursor = (await SyncAsync(site.Company.Client)).Cursor;

        Assert.False((await SyncAsync(site.Company.Client, cursor)).Full);
        Assert.True((await SyncAsync(site.Company.Client, cursor + 1_000_000_000)).Full);
    }

    [Fact]
    public async Task An_issue_with_an_earlier_time_still_shows_the_holder()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;
        var (worker, phone) = await site.Company.AddUserAsync("worker");
        await SyncAsync(client, actions: [Take(site), Return(site)]);

        // Годинник телефона відстає на три години.
        var late = await SyncAsync(phone, actions: [Take(site) with { OccurredAt = DateTime.UtcNow.AddHours(-3) }]);

        Assert.Equal("applied", late.Results.Single().Status);
        Assert.Equal(worker.Id, (await SyncAsync(client)).Changed.Tools.Single(t => t.Id == site.Tool).HolderId);
    }

    [Fact]
    public async Task A_file_without_a_type_or_a_name_does_not_stop_the_batch()
    {
        var site = await NewSiteAsync();
        var json = $$"""
            {"actions":[
              {"id":"{{Guid.NewGuid()}}","type":"tool.take","occurredAt":"{{DateTime.UtcNow:O}}",
               "data":{"toolId":"{{site.Tool}}","locationId":"{{site.Location}}"},"files":[{"content":"{{Convert.ToBase64String(Pixel)}}"}]},
              {"id":"{{Guid.NewGuid()}}","type":"tool.take","occurredAt":"{{DateTime.UtcNow:O}}",
               "data":{"toolId":"{{site.Tool}}","locationId":"{{site.Location}}"},
               "files":[{"kind":"photo","name":"a.{{new string('x', 240)}}","content":"{{Convert.ToBase64String(Pixel)}}"}]}]}
            """;

        var response = await (await site.Company.Client.PostAsync("sync",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"))).ReadAsync<SyncResponseDto>();

        Assert.Equal(["rejected", "applied"], response.Results.Select(r => r.Status));
    }

    [Fact]
    public async Task What_the_database_cannot_store_is_refused_alone_and_for_good()
    {
        var site = await NewSiteAsync();
        var (_, phone) = await site.Company.AddUserAsync("worker");
        var take = Take(site);
        SyncActionDto Damaged(string note, string severity) => Return(site) with
        {
            Data = new SyncActionData
            {
                ToolId = site.Tool,
                LocationId = site.Location,
                Damaged = true,
                DamageNote = note,
                Severity = severity
            }
        };

        var response = await SyncAsync(phone, actions:
        [
            take,
            Damaged(new string('а', 1500), "partial"),
            // Репорт із таким станом сервер не прийме — тоді й повернення не відбувається.
            Damaged("тріснув корпус", "foo"),
            Action("foo\0", new SyncActionData()),
            Action("unknown", new SyncActionData(), files: File(SyncFile.Photo) with { Name = "" }),
            Return(site)
        ]);

        Assert.Equal(["applied", "rejected", "rejected", "rejected", "rejected", "applied"],
            response.Results.Select(r => r.Status));
    }

    [Fact]
    public async Task The_admin_bell_gets_only_what_waits_and_journals_come_in_pages()
    {
        var site = await NewSiteAsync();
        var (_, worker) = await site.Company.AddUserAsync("worker");
        var take = Take(site);
        var broken = Action(SyncActionTypes.ToolReturn, new SyncActionData
        {
            ToolId = site.Tool,
            LocationId = site.Location,
            Damaged = true,
            DamageNote = "Тріснув"
        }, take.Id, files: File(SyncFile.Photo));
        await SyncAsync(worker, actions: [take, broken]);

        var attention = await (await site.Company.Client.GetAsync("tool-valuations/liabilities/attention"))
            .ReadAsync<List<ToolLiabilityAttentionDto>>();
        var forbidden = await worker.GetAsync("tool-valuations/liabilities/attention");

        var entry = Assert.Single(attention);
        Assert.Equal("DamageReported", entry.Liability.Status);
        Assert.StartsWith("worker ", entry.UserName);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Журнал передач: сторінка й загальна кількість у заголовку.
        var other = (await site.Company.AddUserAsync("worker")).User;
        foreach (var _ in Enumerable.Range(0, 3))
        {
            var tool = await NewToolAsync(site.Company);
            await SyncAsync(worker, actions:
            [
                Take(site, tool),
                Action(SyncActionTypes.ToolTransfer, new SyncActionData { ToolId = tool, ToUserId = other.Id })
            ]);
        }
        var response = await site.Company.Client.GetAsync("tool-transfers?_start=0&_end=2");
        var total = await site.Company.Client.GetAsync("tool-transfers");

        Assert.Equal(2, (await response.ReadAsync<List<ToolTransferDto>>()).Count);
        Assert.EndsWith("/3", response.Content.Headers.GetValues("Content-Range").Single());
        Assert.Equal(3, (await total.ReadAsync<List<ToolTransferDto>>()).Count);
    }

    [Fact]
    public async Task A_disabled_device_is_told_apart_from_an_expired_session()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (worker, _) = await company.AddUserAsync("worker");
        var anonymous = factory.CreateClient();

        async Task<AuthenticationResponseDto> SignInAsync() =>
            await (await anonymous.PostAsJsonAsync("auth/login",
                    new global::Api.DTOs.LoginDto(worker.Email, TestCompany.Password)))
                .ReadAsync<AuthenticationResponseDto>();

        Task<HttpResponseMessage> RefreshAsync(AuthenticationResponseDto auth) =>
            anonymous.PostAsJsonAsync("auth/refresh", new RefreshTokenDto(auth.RefreshToken));

        var disabled = await SignInAsync();
        var signedOut = await SignInAsync();
        var sessions = await (await company.Client.GetAsync($"users/{worker.Id}/sessions"))
            .ReadAsync<List<UserSessionDto>>();
        // Найновіший вхід — перший у списку, тож вимикаємо попередній.
        (await company.Client.DeleteAsync($"users/{worker.Id}/sessions/{sessions[1].Id}")).EnsureSuccessStatusCode();
        (await anonymous.PostAsJsonAsync("auth/revoke", new RefreshTokenDto(signedOut.RefreshToken)))
            .EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Forbidden, (await RefreshAsync(disabled)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RefreshAsync(signedOut)).StatusCode);
    }

    [Fact]
    public async Task A_bad_file_rejects_only_its_own_action_and_the_rest_of_the_queue_goes_on()
    {
        var site = await NewSiteAsync();
        var (_, client) = await site.Company.AddUserAsync("worker");
        SyncFileDto Bad(string content) => new(SyncFile.Photo, "a.png", "image/png", content);

        var broken = Take(site) with { Files = [Bad("not base64!")] };
        var html = Take(site) with { Files = [Bad(Convert.ToBase64String("<html></html>"u8.ToArray()))] };
        var empty = Take(site) with { Files = [Bad("")] };
        var pdfPhoto = Take(site) with { Files = [Bad(Convert.ToBase64String("%PDF-1.7 test"u8.ToArray()))] };
        var dependent = Return(site) with { DependsOn = broken.Id };
        var good = Take(site);
        var response = await SyncAsync(client, actions: [broken, html, empty, pdfPhoto, dependent, good]);

        Assert.Equal(["rejected", "rejected", "rejected", "rejected", "rejected", "applied"],
            response.Results.Select(r => r.Status));
        Assert.Equal(["sync_file_broken", "file_not_image", "file_empty", "file_not_image"],
            response.Results.Take(4).Select(r => r.Code));
        // Неприйнятий файл не зберігається, тож адміністратор його не відкриє.
        var problems = await (await site.Company.Client.GetAsync("sync/problems")).ReadAsync<List<SyncProblemDto>>();
        Assert.False(problems.Single(p => p.Id == html.Id).HasFile);
    }

    [Theory]
    [InlineData("application/pdf", "JVBERi0xLjcgdGVzdA==")]
    [InlineData("image/heic", "AAAAGGZ0eXBoZWljAAAAAA==")]
    public async Task A_claim_receipt_may_be_a_pdf_or_heic(string type, string content)
    {
        var site = await NewSiteAsync();
        var (worker, client) = await site.Company.AddUserAsync("worker");
        await SyncAsync(client, actions: Take(site));
        var liabilities = $"tool-valuations/liabilities/worker/{worker.Id}";
        var debt = Assert.Single(await (await site.Company.Client.GetAsync(liabilities))
            .ReadAsync<List<ToolLiabilityDto>>()).Id;
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{debt}/lost",
            new { compensationAmount = 500 })).EnsureSuccessStatusCode();
        SyncActionDto Claim(string file) => Action(SyncActionTypes.LiabilityClaim,
            new SyncActionData { LiabilityId = debt, Description = "Оплатив" },
            files: new SyncFileDto(SyncFile.Receipt, "receipt", "application/octet-stream", file));

        var response = await SyncAsync(client, actions:
            [Claim(Convert.ToBase64String("<html></html>"u8.ToArray())), Claim(content)]);

        Assert.Equal(["rejected", "applied"], response.Results.Select(r => r.Status));
        Assert.Equal("claim_file_type", response.Results[0].Code);
        var receipt = await site.Company.Client.GetAsync($"tool-valuations/liabilities/{debt}/claim/receipt");
        Assert.Equal(type, receipt.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task A_claim_sent_directly_is_checked_by_content_not_by_header()
    {
        var site = await NewSiteAsync();
        var (worker, client) = await site.Company.AddUserAsync("worker");
        await SyncAsync(client, actions: Take(site));
        var debt = Assert.Single(await (await site.Company.Client.GetAsync(
                $"tool-valuations/liabilities/worker/{worker.Id}")).ReadAsync<List<ToolLiabilityDto>>()).Id;
        (await site.Company.Client.PatchAsJsonAsync($"tool-valuations/liabilities/{debt}/lost",
            new { compensationAmount = 500 })).EnsureSuccessStatusCode();

        Task<HttpResponseMessage> SendAsync(byte[] content, string declared)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new(declared);
            return client.PostAsync($"tool-valuations/liabilities/{debt}/claim", new MultipartFormDataContent
            {
                { new StringContent("Оплатив"), "Description" }, { file, "File", "receipt" }
            });
        }

        var disguised = await SendAsync("<html><script>1</script></html>"u8.ToArray(), "application/pdf");
        var real = await SendAsync("%PDF-1.7 test"u8.ToArray(), "application/octet-stream");

        Assert.Equal(HttpStatusCode.BadRequest, disguised.StatusCode);
        Assert.Equal(HttpStatusCode.OK, real.StatusCode);
        var receipt = await site.Company.Client.GetAsync($"tool-valuations/liabilities/{debt}/claim/receipt");
        Assert.Equal("application/pdf", receipt.Content.Headers.ContentType!.MediaType);
    }

    [Fact]
    public async Task A_broken_request_is_refused_as_a_whole()
    {
        var site = await NewSiteAsync();
        var client = site.Company.Client;

        var noType = await client.PostAsJsonAsync("sync", new SyncRequestDto(null, [Take(site) with { Type = "" }]));
        var unknown = await SyncAsync(client, actions: Action("tool.paint", new SyncActionData()));

        Assert.Equal(HttpStatusCode.BadRequest, noType.StatusCode);
        Assert.Equal("rejected", Assert.Single(unknown.Results).Status);
    }
}
