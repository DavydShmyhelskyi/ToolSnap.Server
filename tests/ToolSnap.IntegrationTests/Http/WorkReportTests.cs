using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Modules;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Фотозвіт: створення через синхронізацію, фото, рішення адміністрації, коментарі, ізоляція.</summary>
[Collection(ApiCollection.Name)]
public class WorkReportTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Titled(Guid Id, string Title);

    private static async Task<Guid> IdOfAsync(HttpClient client, string route, string title) =>
        (await (await client.GetAsync(route)).ReadAsync<List<Titled>>()).Single(x => x.Title == title).Id;

    private static async Task<Guid> LocationAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("locations", new CreateLocationDto(
                $"loc-{Guid.NewGuid():N}", await IdOfAsync(client, "location-types", "склад"), null, 50, 30)))
            .ReadAsync<LocationDto>()).Id;

    private static async Task<Guid> ToolAsync(HttpClient client) =>
        (await (await client.PostAsJsonAsync("tools", new CreateToolDto(
                await IdOfAsync(client, "tool-types", "дриль"), null, null,
                await IdOfAsync(client, "tool-statuses", "доступний"), $"sn-{Guid.NewGuid():N}"[..12], 1500m)))
            .ReadAsync<ToolDto>()).Id;

    private static SyncFileDto Photo() => new("photo", "site.png", "image/png", Convert.ToBase64String(Pixel));

    private static SyncActionDto Action(string type, SyncActionData data, params SyncFileDto[] files) =>
        new(Guid.NewGuid(), type, DateTime.UtcNow, null, data, files);

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static Task<HttpResponseMessage> EnableAsync(TestCompany company, string module) =>
        company.Client.PutAsJsonAsync($"modules/{module}", new SetCompanyModuleDto(true));

    [Fact]
    public async Task A_report_with_photos_is_reviewed_and_discussed()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var location = await LocationAsync(company.Client);
        var tool = await ToolAsync(company.Client);
        var create = Action(SyncActionTypes.ReportCreate,
            new SyncActionData { LocationId = location, Note = "Змонтовано 12 м кабелю", ToolIds = [tool] },
            Photo(), Photo());

        var off = await SyncAsync(worker, create);
        Assert.Contains("вимкнено", off.Results.Single().Error);

        await EnableAsync(company, ModuleNames.WorkReport);
        var noPhoto = await SyncAsync(worker, Action(SyncActionTypes.ReportCreate,
            new SyncActionData { LocationId = location, Note = "без фото" }));
        Assert.Equal("Додайте від 1 до 10 фото.", noPhoto.Results.Single().Error);
        var noNote = await SyncAsync(worker, Action(SyncActionTypes.ReportCreate,
            new SyncActionData { LocationId = location }, Photo()));
        Assert.Equal("Опишіть виконану роботу.", noNote.Results.Single().Error);

        var created = await SyncAsync(worker, create with { Id = Guid.NewGuid() });
        Assert.Equal("applied", created.Results.Single().Status);
        var report = Assert.Single(created.Changed.WorkReports);
        Assert.Equal(2, report.Photos.Count);
        Assert.Equal([tool], report.ToolIds);
        Assert.Equal("submitted", report.Status);
        Assert.Null(report.ShiftId);

        // Фото бачать автор і адміністрація.
        var file = await worker.GetAsync($"work-reports/{report.Id}/photos/{report.Photos[0].Id}");
        Assert.Equal(HttpStatusCode.OK, file.StatusCode);
        Assert.Equal("image/png", file.Content.Headers.ContentType?.MediaType);
        Assert.Equal(Pixel, await file.Content.ReadAsByteArrayAsync());
        var (_, colleague) = await company.AddUserAsync("worker");
        Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"work-reports/{report.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await colleague.GetAsync($"work-reports/{report.Id}/photos/{report.Photos[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("work-reports")).StatusCode);

        var listed = await (await company.Client.GetAsync($"work-reports?locationId={location}"))
            .ReadAsync<List<WorkReportDto>>();
        Assert.Equal(report.Id, Assert.Single(listed).Id);

        var silent = await company.Client.PatchAsJsonAsync($"work-reports/{report.Id}/review",
            new ReviewWorkReportDto("needs_info", null));
        Assert.Equal(HttpStatusCode.BadRequest, silent.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.PatchAsJsonAsync($"work-reports/{report.Id}/review",
            new ReviewWorkReportDto("accepted", null))).StatusCode);

        var reviewed = await (await company.Client.PatchAsJsonAsync($"work-reports/{report.Id}/review",
            new ReviewWorkReportDto("needs_info", "Додайте фото щитка"))).ReadAsync<WorkReportDto>();
        Assert.Equal("needs_info", reviewed.Status);
        Assert.NotNull(reviewed.ReviewerName);

        var answered = await SyncAsync(worker, Action(SyncActionTypes.ReportComment,
            new SyncActionData { ReportId = report.Id, Note = "Щиток у підвалі, фото завтра" }));
        Assert.Equal("applied", answered.Results.Single().Status);
        var mine = Assert.Single(answered.Changed.WorkReports);
        Assert.Equal(["Додайте фото щитка", "Щиток у підвалі, фото завтра"], mine.Comments.Select(c => c.Text));
        Assert.Equal("needs_info", mine.Status);

        var foreign = await SyncAsync(colleague, Action(SyncActionTypes.ReportComment,
            new SyncActionData { ReportId = report.Id, Note = "чужий" }));
        Assert.Equal("Звіт не знайдено.", foreign.Results.Single().Error);

        // Інша компанія звіту не бачить і нічого з ним не зробить.
        var other = await TestCompany.RegisterAsync(factory);
        await EnableAsync(other, ModuleNames.WorkReport);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"work-reports/{report.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await other.Client.GetAsync($"work-reports/{report.Id}/photos/{report.Photos[0].Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PatchAsJsonAsync($"work-reports/{report.Id}/review",
            new ReviewWorkReportDto("accepted", null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PostAsJsonAsync($"work-reports/{report.Id}/comments",
            new CommentWorkReportDto("чужий"))).StatusCode);
    }

    [Fact]
    public async Task A_report_made_during_a_shift_is_linked_to_it()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await EnableAsync(company, ModuleNames.WorkReport);
        await EnableAsync(company, ModuleNames.WorkTime);
        var (_, worker) = await company.AddUserAsync("worker");
        var location = await LocationAsync(company.Client);

        var result = await SyncAsync(worker,
            new SyncActionDto(Guid.NewGuid(), SyncActionTypes.ShiftStart, DateTime.UtcNow.AddHours(-1), null,
                new SyncActionData { LocationId = location }, []),
            Action(SyncActionTypes.ReportCreate, new SyncActionData { LocationId = location, Note = "Готово" }, Photo()));

        var shift = Assert.Single(result.Changed.WorkShifts);
        Assert.Equal(shift.Id, Assert.Single(result.Changed.WorkReports).ShiftId);
    }
}
