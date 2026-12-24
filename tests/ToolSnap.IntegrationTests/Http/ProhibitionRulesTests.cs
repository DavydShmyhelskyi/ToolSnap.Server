using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Modules;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>
/// Серверні заборони: повторне повернення, передача закритої видачі, «остання видача»,
/// статуси «втрачений» і «на обслуговуванні», скасування видачі.
/// </summary>
[Collection(ApiCollection.Name)]
public class ProhibitionRulesTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient WorkerClient, Guid Location);

    private static async Task<Guid> IdOfAsync(HttpClient client, string list, string title)
        => (await (await client.GetAsync(list)).ReadAsync<List<JsonElement>>())
            .Single(x => x.GetProperty("title").GetString() == title)
            .GetProperty("id").GetGuid();

    private static async Task<Guid> CreatedIdAsync<TBody>(HttpClient client, string route, TBody body)
        => (await (await client.PostAsJsonAsync(route, body)).ReadAsync<JsonElement>()).GetProperty("id").GetGuid();

    private async Task<Site> SiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (user, worker) = await company.AddUserAsync("worker");
        var location = await CreatedIdAsync(company.Client, "locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", await IdOfAsync(company.Client, "location-types", "склад"), null, 50, 30));
        return new Site(company, user, worker, location);
    }

    private static async Task<Guid> ToolAsync(Site site, string status = "доступний") =>
        await CreatedIdAsync(site.Company.Client, "tools", new CreateToolDto(
            await IdOfAsync(site.Company.Client, "tool-types", "дриль"), null, null,
            await IdOfAsync(site.Company.Client, "tool-statuses", status), $"sn-{Guid.NewGuid():N}"[..12], 1500m));

    private static async Task<Guid> DetectedAsync(HttpClient client)
    {
        var session = await CreatedIdAsync(client, "photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(client, "action-types", "take")));
        using var photo = new MultipartFormDataContent { { new StringContent(session.ToString()), "PhotoSessionId" } };
        var file = new ByteArrayContent(Pixel);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        photo.Add(file, "File", "photo.png");
        (await client.PostAsync("photos-for-detection", photo)).EnsureSuccessStatusCode();
        return await CreatedIdAsync(client, "detected-tools", new CreateDetectedToolDto(
            session, await IdOfAsync(client, "tool-types", "дриль"), null, null, null, 0.9f, false));
    }

    private static async Task<HttpResponseMessage> TakeAsync(Site site, Guid tool, bool batch = false)
    {
        var detected = await DetectedAsync(site.WorkerClient);
        return batch
            ? await site.WorkerClient.PostAsJsonAsync("tool-assignments/batch", new CreateToolAssignmentsBatchDto(
                [new CreateToolAssignmentsBatchItemDto(detected, tool, site.Worker.Id, site.Location)]))
            : await site.WorkerClient.PostAsJsonAsync("tool-assignments", new CreateToolAssignmentDto(
                detected, tool, site.Worker.Id, site.Location));
    }

    private static async Task<Guid> TakenAsync(Site site, Guid tool) =>
        (await (await TakeAsync(site, tool)).ReadAsync<ToolAssignmentDto>()).Id;

    private static async Task<HttpResponseMessage> ReturnAsync(Site site, Guid assignment, bool damaged = false) =>
        await site.WorkerClient.PatchAsJsonAsync($"tool-assignments/{assignment}/return",
            new ReturnToolAssignmentDto(site.Location, await DetectedAsync(site.WorkerClient),
                damaged, null, damaged ? "тріснув корпус" : null));

    private async Task<List<ToolLiability>> LiabilitiesAsync(Guid assignment)
    {
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var id = new ToolAssignmentId(assignment);
        return await context.ToolLiabilities.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.ToolAssignmentId == id).ToListAsync();
    }

    [Fact]
    public async Task A_second_return_is_refused_for_single_and_batch_routes()
    {
        var site = await SiteAsync();
        var assignment = await TakenAsync(site, await ToolAsync(site));
        (await ReturnAsync(site, assignment)).EnsureSuccessStatusCode();

        var again = await ReturnAsync(site, assignment);
        var batch = await site.WorkerClient.PostAsJsonAsync("tool-assignments/batch/return",
            new ReturnToolAssignmentsBatchDto([new ReturnToolAssignmentsBatchItemDto(
                assignment, site.Location, await DetectedAsync(site.WorkerClient))]));

        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, batch.StatusCode);
    }

    [Fact]
    public async Task A_damaged_return_cancels_the_transfer_and_the_report_survives_a_late_accept()
    {
        var site = await SiteAsync();
        var (receiver, receiverClient) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        var assignment = await TakenAsync(site, tool);
        var transfer = await (await site.WorkerClient.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(site.Worker.Id, receiver.Id, tool))).ReadAsync<ToolTransferDto>();

        (await ReturnAsync(site, assignment, damaged: true)).EnsureSuccessStatusCode();
        var accept = await receiverClient.PatchAsJsonAsync($"tool-transfers/{transfer.Id}/accept",
            new RespondToToolTransferDto(receiver.Id));
        var after = await (await receiverClient.GetAsync($"tool-transfers/{transfer.Id}")).ReadAsync<ToolTransferDto>();

        Assert.Equal(HttpStatusCode.Conflict, accept.StatusCode);
        Assert.Equal("Cancelled", after.Status);
        var report = Assert.Single(await LiabilitiesAsync(assignment));
        Assert.Equal(ToolLiabilityStatus.DamageReported, report.Status);
        Assert.Null(report.ClosedAt);
    }

    [Fact]
    public async Task A_tool_taken_again_is_found_by_time_not_by_random_id()
    {
        var site = await SiteAsync();
        var tool = await ToolAsync(site);
        // Кілька видач поспіль: серед випадкових GUID остання за часом майже напевно не найбільша.
        for (var i = 0; i < 4; i++)
            (await ReturnAsync(site, await TakenAsync(site, tool))).EnsureSuccessStatusCode();
        var last = await TakenAsync(site, tool);

        var found = await (await site.WorkerClient.GetAsync(
            $"tool-assignments/user/{site.Worker.Id}/tool/{tool}/search")).ReadAsync<ToolAssignmentDto>();
        await site.Company.Client.PutAsJsonAsync($"modules/{ModuleNames.ToolRental}", new SetCompanyModuleDto(true));
        var renter = await (await site.Company.Client.PostAsJsonAsync("renters",
            new CreateRenterDto("Клієнт", null, null))).ReadAsync<RenterDto>();
        var rent = await site.Company.Client.PostAsJsonAsync("rentals", new CreateRentalDto(
            renter.Id, null, DateTime.UtcNow.AddDays(1), 0, 0, null, [new CreateRentalItemDto(tool, 100m)]));

        Assert.Equal(last, found.Id);
        Assert.Equal(HttpStatusCode.BadRequest, rent.StatusCode);
    }

    [Theory]
    [InlineData("втрачений")]
    [InlineData("на обслуговуванні")]
    [InlineData("списаний")]
    public async Task A_lost_or_serviced_tool_cannot_be_taken_transferred_or_rented(string status)
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var tool = await ToolAsync(site, status);
        var (receiver, receiverClient) = await site.Company.AddUserAsync("worker");

        var single = await TakeAsync(site, tool);
        var batch = await TakeAsync(site, tool, batch: true);
        var sync = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            new SyncActionDto(Guid.NewGuid(), SyncActionTypes.ToolTake, DateTime.UtcNow, null,
                new SyncActionData { ToolId = tool, LocationId = site.Location },
                [new SyncFileDto("photo", "p.png", "image/png", Convert.ToBase64String(Pixel))])
        ]))).ReadAsync<SyncResponseDto>();

        // Статус змінили, коли інструмент уже на руках.
        var held = await ToolAsync(site);
        await TakenAsync(site, held);
        var pendingTool = await ToolAsync(site);
        await TakenAsync(site, pendingTool);
        var pending = await (await site.WorkerClient.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(site.Worker.Id, receiver.Id, pendingTool))).ReadAsync<ToolTransferDto>();
        var blockedId = await IdOfAsync(client, "tool-statuses", status);
        foreach (var id in new[] { held, pendingTool })
            (await client.PatchAsJsonAsync($"tools/{id}/change-status", new ChangeToolStatusDto(blockedId)))
                .EnsureSuccessStatusCode();
        var transfer = await site.WorkerClient.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(site.Worker.Id, receiver.Id, held));
        var accept = await receiverClient.PatchAsJsonAsync($"tool-transfers/{pending.Id}/accept",
            new RespondToToolTransferDto(receiver.Id));

        await client.PutAsJsonAsync($"modules/{ModuleNames.ToolRental}", new SetCompanyModuleDto(true));
        var renter = await (await client.PostAsJsonAsync("renters",
            new CreateRenterDto("Клієнт", null, null))).ReadAsync<RenterDto>();
        var rent = await client.PostAsJsonAsync("rentals", new CreateRentalDto(
            renter.Id, null, DateTime.UtcNow.AddDays(1), 0, 0, null, [new CreateRentalItemDto(tool, 100m)]));

        Assert.Equal(HttpStatusCode.Conflict, single.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, batch.StatusCode);
        Assert.Equal("rejected", Assert.Single(sync.Results).Status);
        Assert.Equal(HttpStatusCode.Conflict, transfer.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, accept.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rent.StatusCode);
    }

    [Fact]
    public async Task Registering_a_lost_tool_with_assignment_creates_nothing()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var before = (await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>()).Count;
        var file = new ByteArrayContent(Pixel);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent
        {
            { new StringContent(site.Company.Owner.Id.ToString()), "UserId" },
            { new StringContent((await IdOfAsync(client, "action-types", "take")).ToString()), "ActionTypeId" },
            { new StringContent((await IdOfAsync(client, "photo-types", "front")).ToString()), "PhotoTypeId" },
            { new StringContent(site.Location.ToString()), "LocationId" },
            { new StringContent((await IdOfAsync(client, "tool-types", "дриль")).ToString()), "ToolTypeId" },
            { new StringContent((await IdOfAsync(client, "tool-statuses", "втрачений")).ToString()), "ToolStatusId" },
            { new StringContent("100"), "Price" },
            { file, "File", "photo.png" }
        };

        var response = await client.PostAsync("tools/with-assignment", form);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(before, (await (await client.GetAsync("tools")).ReadAsync<List<ToolDto>>()).Count);
    }

    [Fact]
    public async Task A_worker_adds_neither_tools_nor_catalogue_photos_but_still_photographs_actions()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var tool = await ToolAsync(site);
        var photoType = await IdOfAsync(client, "photo-types", "front");
        MultipartFormDataContent Form(params (string Name, object Value)[] fields)
        {
            var file = new ByteArrayContent(Pixel);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            var form = new MultipartFormDataContent { { file, "File", "photo.png" } };
            foreach (var (name, value) in fields)
                form.Add(new StringContent(value.ToString()!), name);
            return form;
        }

        foreach (var (route, form) in new[]
                 {
                     ("tools/with-assignment", Form(("UserId", site.Worker.Id))),
                     ("tool-photos", Form(("ToolId", tool), ("PhotoTypeId", photoType))),
                     ("vehicle-photos", Form(("VehicleId", Guid.NewGuid()), ("PhotoTypeId", photoType)))
                 })
            Assert.Equal((route, HttpStatusCode.Forbidden),
                (route, (await site.WorkerClient.PostAsync(route, form)).StatusCode));
        Assert.Equal(HttpStatusCode.Created, (await client.PostAsync("tool-photos",
            Form(("ToolId", tool), ("PhotoTypeId", photoType)))).StatusCode);

        // Фото взяття й повернення працівник знімає, як і раніше.
        var session = await (await site.WorkerClient.PostAsJsonAsync("photo-sessions", new CreatePhotoSessionDto(
            50, 30, await IdOfAsync(client, "action-types", "take")))).ReadAsync<PhotoSessionDto>();
        Assert.Equal(HttpStatusCode.Created, (await site.WorkerClient.PostAsync("photos-for-detection",
            Form(("PhotoSessionId", session.Id)))).StatusCode);
    }

    [Fact]
    public async Task Cancelling_an_assignment_frees_the_tool_and_is_not_a_return()
    {
        var site = await SiteAsync();
        var client = site.Company.Client;
        var (receiver, _) = await site.Company.AddUserAsync("worker");
        var tool = await ToolAsync(site);
        var assignment = await TakenAsync(site, tool);
        var transfer = await (await site.WorkerClient.PostAsJsonAsync("tool-transfers",
            new InitiateToolTransferDto(site.Worker.Id, receiver.Id, tool))).ReadAsync<ToolTransferDto>();

        var byWorker = await site.WorkerClient.PatchAsJsonAsync($"tool-assignments/{assignment}/cancel",
            new CancelToolAssignmentDto("помилка"));
        var noReason = await client.PatchAsJsonAsync($"tool-assignments/{assignment}/cancel",
            new CancelToolAssignmentDto("  "));
        var cancelled = await (await client.PatchAsJsonAsync($"tool-assignments/{assignment}/cancel",
            new CancelToolAssignmentDto("видали не той інструмент"))).ReadAsync<ToolAssignmentDto>();
        var twice = await client.PatchAsJsonAsync($"tool-assignments/{assignment}/cancel",
            new CancelToolAssignmentDto("ще раз"));
        var deleted = await client.DeleteAsync($"tool-assignments/{assignment}");
        var after = await (await client.GetAsync($"tool-transfers/{transfer.Id}")).ReadAsync<ToolTransferDto>();
        var stats = await (await client.GetAsync("statistics/company")).ReadAsync<JsonElement>();
        var retaken = await TakeAsync(site, tool);

        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal(site.Company.Owner.Id, cancelled.CancelledByUserId);
        Assert.Equal("видали не той інструмент", cancelled.CancelReason);
        Assert.NotNull(cancelled.CancelledAt);
        Assert.Equal(HttpStatusCode.Conflict, twice.StatusCode);
        Assert.False(deleted.IsSuccessStatusCode);
        Assert.Equal("Cancelled", after.Status);
        var liability = Assert.Single(await LiabilitiesAsync(assignment));
        Assert.Equal(ToolLiabilityStatus.Cancelled, liability.Status);
        Assert.Null(liability.CompensationAmount);
        Assert.NotNull(liability.ClosedAt);
        Assert.Equal(0, stats.GetProperty("takes").GetInt32());
        Assert.Equal(0, stats.GetProperty("returns").GetInt32());
        Assert.True(retaken.IsSuccessStatusCode, await retaken.Content.ReadAsStringAsync());
    }
}
