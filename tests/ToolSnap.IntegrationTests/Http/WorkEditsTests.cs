using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Api.DTOs;
using Application.Common.EditPolicy;
using Application.Common.Settings;
using Domain.Models.EditPolicy;
using Domain.Models.Modules;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Правки своїх змін і фотозвітів: строк, перетини, історія.</summary>
[Collection(ApiCollection.Name)]
public class WorkEditsTests(ApiFactory factory)
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    private sealed record Site(TestCompany Company, UserDto Worker, HttpClient WorkerClient, Guid Location);

    private async Task<Site> SiteAsync()
    {
        var company = await TestCompany.RegisterAsync(factory);
        (await company.Client.PutAsJsonAsync($"modules/{ModuleNames.WorkTime}", new SetCompanyModuleDto(true)))
            .EnsureSuccessStatusCode();
        (await company.Client.PutAsJsonAsync($"modules/{ModuleNames.WorkReport}", new SetCompanyModuleDto(true)))
            .EnsureSuccessStatusCode();
        var (user, worker) = await company.AddUserAsync("worker");
        var types = await (await company.Client.GetAsync("location-types")).ReadAsync<List<JsonElement>>();
        var location = await (await company.Client.PostAsJsonAsync("locations", new CreateLocationDto(
            $"loc-{Guid.NewGuid():N}", types[0].GetProperty("id").GetGuid(), null, 50, 30))).ReadAsync<LocationDto>();
        return new Site(company, user, worker, location.Id);
    }

    private static SaveOwnShiftDto Shift(Site site, DateTime start, double hours, string reason = "забув відмітити",
        params OwnBreakDto[] breaks) => new(site.Location, start, start.AddHours(hours), breaks, reason);

    private static DateTime Yesterday => DateTime.UtcNow.Date.AddDays(-1).AddHours(6);

    [Fact]
    public void The_deadline_is_the_earlier_of_the_two_limits_by_kyiv_time()
    {
        var kyiv = NotificationTime.Resolve("Europe/Kyiv");
        var policy = new CompanyEditPolicy();
        DateTime Local(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(utc, kyiv);

        // Середина місяця: сім днів від події.
        var middle = EditDeadline.For(new DateTime(2026, 12, 10, 8, 0, 0, DateTimeKind.Utc), policy, kyiv);
        // Кінець жовтня 2026: 1 листопада — неділя, тож період закривається в понеділок 2-го о 9:00.
        var end = EditDeadline.For(new DateTime(2026, 10, 30, 8, 0, 0, DateTimeKind.Utc), policy, kyiv);

        Assert.Equal(new DateTime(2026, 12, 17, 23, 59, 59), Local(middle));
        Assert.Equal(new DateTime(2026, 11, 2, 9, 0, 0), Local(end));
    }

    [Fact]
    public async Task A_worker_adds_and_edits_shifts_without_approval_and_the_history_shows_the_difference()
    {
        var site = await SiteAsync();

        var added = await (await site.WorkerClient.PostAsJsonAsync("work-shifts/manual", Shift(site, Yesterday, 8)))
            .ReadAsync<WorkShiftDto>();
        var changed = await (await site.WorkerClient.PatchAsJsonAsync($"work-shifts/{added.Id}/own",
                Shift(site, Yesterday, 9, "пішов пізніше",
                    new OwnBreakDto(Yesterday.AddHours(4), Yesterday.AddHours(4.5)))))
            .ReadAsync<WorkShiftDto>();
        var edits = await (await site.Company.Client.GetAsync($"work-shifts/{added.Id}/edits"))
            .ReadAsync<List<WorkShiftEditDto>>();

        Assert.Equal(("manual", 480), (added.Source, added.WorkedMinutes));
        Assert.Null(added.EditedAt);
        Assert.Equal(510, changed.WorkedMinutes);
        Assert.NotNull(changed.EditedAt);
        var edit = Assert.Single(edits);
        Assert.Equal(("пішов пізніше", 480, 510), (edit.Reason, edit.OldWorkedMinutes!.Value,
            edit.NewWorkedMinutes!.Value));
        Assert.Equal(site.Worker.Id, edit.EditedBy);
    }

    [Fact]
    public async Task An_own_edit_reaches_the_phone_with_the_next_sync()
    {
        var site = await SiteAsync();
        var added = await (await site.WorkerClient.PostAsJsonAsync("work-shifts/manual", Shift(site, Yesterday, 8)))
            .ReadAsync<WorkShiftDto>();
        var first = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null, [])))
            .ReadAsync<SyncResponseDto>();

        (await site.WorkerClient.PatchAsJsonAsync($"work-shifts/{added.Id}/own", Shift(site, Yesterday, 9)))
            .EnsureSuccessStatusCode();
        var next = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(first.Cursor, [])))
            .ReadAsync<SyncResponseDto>();

        Assert.False(next.Full);
        var shift = next.Changed.WorkShifts.Single(s => s.Id == added.Id);
        Assert.Equal(540, shift.WorkedMinutes);
        Assert.NotNull(shift.EditedAt);
    }

    [Fact]
    public async Task Overlaps_future_time_missing_reason_and_expired_dates_are_refused()
    {
        var site = await SiteAsync();
        (await site.WorkerClient.PostAsJsonAsync("work-shifts/manual", Shift(site, Yesterday, 8)))
            .EnsureSuccessStatusCode();
        var old = DateTime.UtcNow.AddDays(-60);

        async Task<HttpStatusCode> Add(SaveOwnShiftDto dto, HttpClient? client = null) =>
            (await (client ?? site.WorkerClient).PostAsJsonAsync("work-shifts/manual", dto)).StatusCode;

        Assert.Equal(HttpStatusCode.BadRequest, await Add(Shift(site, Yesterday.AddHours(1), 2)));
        Assert.Equal(HttpStatusCode.BadRequest, await Add(Shift(site, DateTime.UtcNow.AddHours(1), 1)));
        Assert.Equal(HttpStatusCode.BadRequest, await Add(Shift(site, Yesterday.AddDays(-1), 2, "  ")));
        Assert.Equal(HttpStatusCode.BadRequest, await Add(Shift(site, old, 2)));
        // Адміністратор редагує й після строку.
        Assert.Equal(HttpStatusCode.OK, await Add(Shift(site, old, 2), site.Company.Client));
    }

    [Fact]
    public async Task The_policy_is_set_by_the_administrator_and_enforced_by_the_server()
    {
        var site = await SiteAsync();

        var byWorker = await site.WorkerClient.PutAsJsonAsync("edit-policy", new EditPolicyDto(30, 1, 9));
        (await site.Company.Client.PutAsJsonAsync("edit-policy", new EditPolicyDto(0, 1, 9))).EnsureSuccessStatusCode();
        var policy = await (await site.WorkerClient.GetAsync("edit-policy")).ReadAsync<EditPolicyDto>();
        var tooLate = await site.WorkerClient.PostAsJsonAsync("work-shifts/manual",
            Shift(site, DateTime.UtcNow.AddDays(-3), 2));

        Assert.Equal(HttpStatusCode.Forbidden, byWorker.StatusCode);
        Assert.Equal(new EditPolicyDto(0, 1, 9), policy);
        Assert.Equal(HttpStatusCode.BadRequest, tooLate.StatusCode);
    }

    private static async Task<WorkReportDto> ReportAsync(Site site, int photos)
    {
        var note = $"було {Guid.NewGuid()}";
        var file = new SyncFileDto("photo", "a.png", "image/png", Convert.ToBase64String(Pixel));
        var sync = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            new SyncActionDto(Guid.NewGuid(), "report.create", DateTime.UtcNow.AddMinutes(-5), null,
                new() { LocationId = site.Location, Note = note }, Enumerable.Repeat(file, photos).ToList())
        ]))).ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", sync.Results[0].Status);
        return sync.Changed.WorkReports.Single(r => r.Note == note);
    }

    [Fact]
    public async Task Simultaneous_changes_of_a_report_keep_the_photo_limits()
    {
        var site = await SiteAsync();
        for (var round = 0; round < 4; round++)
        {
            var two = await ReportAsync(site, 2);
            await Task.WhenAll(two.Photos.Select(p =>
                site.WorkerClient.DeleteAsync($"work-reports/{two.Id}/photos/{p.Id}")));
            var left = await (await site.Company.Client.GetAsync($"work-reports/{two.Id}")).ReadAsync<WorkReportDto>();
            Assert.Single(left.Photos);
        }

        var nine = await ReportAsync(site, 9);
        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ =>
        {
            var file = new ByteArrayContent(Pixel);
            file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
            return site.WorkerClient.PostAsync($"work-reports/{nine.Id}/photos",
                new MultipartFormDataContent { { file, "File", "b.png" } });
        }));
        var full = await (await site.Company.Client.GetAsync($"work-reports/{nine.Id}")).ReadAsync<WorkReportDto>();
        Assert.Equal(10, full.Photos.Count);
    }

    [Fact]
    public async Task A_report_changed_after_the_decision_is_not_left_accepted()
    {
        var site = await SiteAsync();
        for (var round = 0; round < 12; round++)
        {
            var report = await ReportAsync(site, 1);
            await Task.WhenAll(
                site.WorkerClient.PatchAsJsonAsync($"work-reports/{report.Id}", new EditWorkReportDto("стало")),
                site.Company.Client.PatchAsJsonAsync($"work-reports/{report.Id}/review", new ReviewWorkReportDto("accepted", null)));

            var after = await (await site.Company.Client.GetAsync($"work-reports/{report.Id}")).ReadAsync<WorkReportDto>();
            Assert.Equal("стало", after.Note);
            Assert.Equal(after.ReviewedAt > after.EditedAt ? "accepted" : "submitted", after.Status);
        }
    }

    [Fact]
    public async Task A_shift_that_came_after_the_deadline_is_marked_and_still_counted()
    {
        var site = await SiteAsync();
        async Task ShiftAsync(DateTime start)
        {
            var begin = new SyncActionDto(Guid.NewGuid(), "shift.start", start, null, new() { LocationId = site.Location });
            var sync = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
                [begin, new SyncActionDto(Guid.NewGuid(), "shift.end", start.AddHours(8), begin.Id, new())]))).ReadAsync<SyncResponseDto>();
            Assert.All(sync.Results, r => Assert.Equal("applied", r.Status));
        }

        await ShiftAsync(DateTime.UtcNow.AddDays(-20));
        await ShiftAsync(DateTime.UtcNow.AddHours(-9));

        var shifts = await (await site.Company.Client.GetAsync(
            $"work-shifts?from={DateTime.UtcNow.AddDays(-30):yyyy-MM-dd}&to={DateTime.UtcNow.AddDays(1):yyyy-MM-dd}"))
            .ReadAsync<List<WorkShiftDto>>();
        Assert.Equal([true, false], shifts.OrderBy(s => s.StartedAt).Select(s => s.ReceivedLate));
        Assert.All(shifts, s => Assert.Equal(480, s.WorkedMinutes));
    }

    [Fact]
    public async Task A_report_made_after_midnight_belongs_to_the_new_local_day()
    {
        var site = await SiteAsync();
        // 22:46 за UTC — у Києві вже наступна доба.
        var utcDay = DateTime.UtcNow.Date.AddDays(-3);
        var sync = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            new SyncActionDto(Guid.NewGuid(), "report.create", utcDay.AddHours(22).AddMinutes(46), null,
                new() { LocationId = site.Location, Note = "нічний" },
                [new SyncFileDto("photo", "a.png", "image/png", Convert.ToBase64String(Pixel))])
        ]))).ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", sync.Results[0].Status);
        async Task<int> CountAsync(HttpClient client, string route, DateTime day) => (await (await client.GetAsync(
            $"{route}?from={day:yyyy-MM-dd}&to={day:yyyy-MM-dd}")).ReadAsync<List<WorkReportDto>>()).Count;

        Assert.Equal((0, 1), (await CountAsync(site.Company.Client, "work-reports", utcDay),
            await CountAsync(site.Company.Client, "work-reports", utcDay.AddDays(1))));
        Assert.Equal((0, 1), (await CountAsync(site.WorkerClient, "work-reports/my", utcDay),
            await CountAsync(site.WorkerClient, "work-reports/my", utcDay.AddDays(1))));
    }

    [Fact]
    public async Task A_report_is_edited_and_removed_photos_are_kept()
    {
        var site = await SiteAsync();
        var sync = await (await site.WorkerClient.PostAsJsonAsync("sync", new SyncRequestDto(null,
        [
            new SyncActionDto(Guid.NewGuid(), "report.create", DateTime.UtcNow.AddMinutes(-5), null,
                new() { LocationId = site.Location, Note = "було" },
                [new SyncFileDto("photo", "a.png", "image/png", Convert.ToBase64String(Pixel))])
        ]))).ReadAsync<SyncResponseDto>();
        Assert.Equal("applied", sync.Results[0].Status);
        var report = sync.Changed.WorkReports.Single();

        (await site.WorkerClient.PatchAsJsonAsync($"work-reports/{report.Id}", new EditWorkReportDto("стало")))
            .EnsureSuccessStatusCode();
        var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Pixel);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        form.Add(file, "File", "b.png");
        (await site.WorkerClient.PostAsync($"work-reports/{report.Id}/photos", form)).EnsureSuccessStatusCode();
        (await site.WorkerClient.DeleteAsync($"work-reports/{report.Id}/photos/{report.Photos[0].Id}"))
            .EnsureSuccessStatusCode();
        var (_, other) = await site.Company.AddUserAsync("worker");
        var foreign = await other.PatchAsJsonAsync($"work-reports/{report.Id}", new EditWorkReportDto("чуже"));
        var after = await (await site.Company.Client.GetAsync($"work-reports/{report.Id}"))
            .ReadAsync<WorkReportDto>();
        var edits = await (await site.Company.Client.GetAsync($"work-reports/{report.Id}/edits"))
            .ReadAsync<List<WorkReportEditDto>>();
        var removed = await site.Company.Client.GetAsync($"work-reports/{report.Id}/photos/{report.Photos[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal("стало", after.Note);
        Assert.NotNull(after.EditedAt);
        Assert.Single(after.Photos);
        Assert.Equal(3, edits.Count);
        Assert.Equal(("було", "стало"), (edits[0].OldNote, edits[0].NewNote));
        // Прибране фото не стерте.
        Assert.True(removed.IsSuccessStatusCode);
    }
}
