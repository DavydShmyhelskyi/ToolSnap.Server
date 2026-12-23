using System.Net;
using System.Net.Http.Json;
using Api.DTOs;
using Application.Entities.Sync;
using Domain.Models.Modules;
using Domain.Models.WorkTime;
using Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ToolSnap.IntegrationTests.Http;

/// <summary>Модулі компанії й робочий час: вмикання, зміни через синхронізацію, табель, виправлення.</summary>
[Collection(ApiCollection.Name)]
public class WorkTimeTests(ApiFactory factory)
{
    private sealed record Titled(Guid Id, string Title);

    private static async Task<Guid> LocationAsync(HttpClient client)
    {
        var type = (await (await client.GetAsync("location-types")).ReadAsync<List<Titled>>())
            .Single(x => x.Title == "склад").Id;
        return (await (await client.PostAsJsonAsync("locations",
                new CreateLocationDto($"loc-{Guid.NewGuid():N}", type, null, 50, 30)))
            .ReadAsync<LocationDto>()).Id;
    }

    private static Task<HttpResponseMessage> SetModuleAsync(HttpClient client, string module, bool enabled) =>
        client.PutAsJsonAsync($"modules/{module}", new SetCompanyModuleDto(enabled));

    private static async Task<SyncResponseDto> SyncAsync(HttpClient client, params SyncActionDto[] actions) =>
        await (await client.PostAsJsonAsync("sync", new SyncRequestDto(null, actions))).ReadAsync<SyncResponseDto>();

    private static SyncActionDto Action(string type, DateTime at, SyncActionData? data = null) =>
        new(Guid.NewGuid(), type, at, null, data ?? new SyncActionData(), []);

    [Fact]
    public async Task A_module_is_off_until_the_owner_enables_it()
    {
        var company = await TestCompany.RegisterAsync(factory);
        var (_, worker) = await company.AddUserAsync("worker");
        var location = await LocationAsync(company.Client);

        Assert.Equal(HttpStatusCode.NotFound, (await worker.GetAsync("work-shifts/my")).StatusCode);
        var refused = await SyncAsync(worker, Action(SyncActionTypes.ShiftStart, DateTime.UtcNow,
            new SyncActionData { LocationId = location }));
        Assert.Equal("rejected", refused.Results.Single().Status);
        Assert.Contains("вимкнено", refused.Results.Single().Error);
        Assert.Empty(refused.Subscription!.Modules);

        Assert.Equal(HttpStatusCode.Forbidden, (await SetModuleAsync(worker, ModuleNames.WorkTime, true)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SetModuleAsync(company.Client, "payroll", true)).StatusCode);

        var modules = await (await SetModuleAsync(company.Client, ModuleNames.WorkTime, true))
            .ReadAsync<List<CompanyModuleDto>>();
        Assert.True(modules.Single(m => m.Module == ModuleNames.WorkTime).Enabled);
        Assert.False(modules.Single(m => m.Module == ModuleNames.ToolRental).Enabled);

        var subscription = await (await worker.GetAsync("subscription")).ReadAsync<SubscriptionDto>();
        Assert.Equal([ModuleNames.WorkTime], subscription.Modules);
        Assert.Equal(HttpStatusCode.OK, (await worker.GetAsync("work-shifts/my")).StatusCode);

        // Вимкнення не видаляє даних: модуль знову ховається, але ввімкнути можна будь-коли.
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, false);
        Assert.Equal(HttpStatusCode.NotFound, (await worker.GetAsync("work-shifts/my")).StatusCode);
    }

    [Fact]
    public async Task A_shift_with_a_break_is_counted_and_appears_on_the_phone()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, true);
        var (user, worker) = await company.AddUserAsync("worker");
        var location = await LocationAsync(company.Client);
        var start = DateTime.UtcNow.AddHours(-5);

        var result = await SyncAsync(worker,
            Action(SyncActionTypes.ShiftStart, start, new SyncActionData { LocationId = location, Latitude = 50.1, Longitude = 30.2 }),
            Action(SyncActionTypes.ShiftStart, start.AddMinutes(1), new SyncActionData { LocationId = location }),
            Action(SyncActionTypes.BreakStart, start.AddHours(2)),
            Action(SyncActionTypes.BreakEnd, start.AddHours(3)),
            Action(SyncActionTypes.BreakEnd, start.AddHours(3).AddMinutes(1)),
            Action(SyncActionTypes.ShiftEnd, start.AddHours(4)));

        Assert.Equal(["applied", "rejected", "applied", "applied", "rejected", "applied"],
            result.Results.Select(r => r.Status));
        Assert.Equal("Зміна вже відкрита.", result.Results[1].Error);

        var shift = Assert.Single(result.Changed.WorkShifts);
        Assert.Equal(180, shift.WorkedMinutes);
        Assert.Single(shift.Breaks);
        Assert.Equal(50.1, shift.StartLatitude);
        Assert.False(shift.NeedsReview);

        var ended = await SyncAsync(worker, Action(SyncActionTypes.ShiftEnd, DateTime.UtcNow));
        Assert.Equal("Відкритої зміни немає.", ended.Results.Single().Error);

        var mine = await (await worker.GetAsync("work-shifts/my")).ReadAsync<List<WorkShiftDto>>();
        Assert.Equal(shift.Id, Assert.Single(mine).Id);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.GetAsync("work-shifts")).StatusCode);

        var all = await (await company.Client.GetAsync($"work-shifts?userId={user.Id}")).ReadAsync<List<WorkShiftDto>>();
        Assert.Equal(user.FullName, Assert.Single(all).UserName);

        var stats = await (await company.Client.GetAsync("statistics/work-time")).ReadAsync<WorkTimeStatsDto>();
        Assert.Equal(180, stats.Workers.Single(w => w.UserId == user.Id).WorkedMinutes);
    }

    // Зміна 22:00–06:00 за Києвом. Восени того ранку годинник переводять назад (9 годин), навесні — вперед (7).
    [Theory]
    [InlineData("2026-12-10T20:00Z", "2026-12-11T04:00Z", "2026-12-10", 120, "2026-12-11", 360)]
    [InlineData("2026-10-24T19:00Z", "2026-10-25T04:00Z", "2026-10-24", 120, "2026-10-25", 420)]
    [InlineData("2026-03-28T20:00Z", "2026-03-29T03:00Z", "2026-03-28", 120, "2026-03-29", 300)]
    public async Task A_night_shift_is_split_at_the_local_midnight(
        string start, string end, string firstDay, int firstMinutes, string secondDay, int secondMinutes)
    {
        var company = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, true);
        var location = await LocationAsync(company.Client);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var shift = WorkShift.Start(new(company.Owner.Id), new(location), DateTimeOffset.Parse(start).UtcDateTime,
                null, null, WorkShiftSources.Manual, "тест");
            shift.End(DateTimeOffset.Parse(end).UtcDateTime, null, null);
            db.WorkShifts.Add(shift);
            await db.SaveChangesAsync();
        }

        async Task<WorkTimeStatsDto> StatsAsync(string from, string to) => await (await company.Client.GetAsync(
            $"statistics/work-time?from={from}&to={to}")).ReadAsync<WorkTimeStatsDto>();
        var days = Assert.Single((await StatsAsync(firstDay, secondDay)).Workers).Days;

        Assert.Equal([(DateOnly.Parse(firstDay), firstMinutes), (DateOnly.Parse(secondDay), secondMinutes)],
            days.Select(d => (d.Day, d.WorkedMinutes)));
        // Межі самого періоду — теж місцеві: другий день окремо не забирає хвилин у першого.
        Assert.Equal(secondMinutes, (await StatsAsync(secondDay, secondDay)).WorkedMinutes);
    }

    [Fact]
    public async Task A_late_end_does_not_cover_a_shift_recorded_meanwhile()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, true);
        var (_, worker) = await company.AddUserAsync("worker");
        var place = new SyncActionData { LocationId = await LocationAsync(company.Client) };
        var now = DateTime.UtcNow;

        var result = await SyncAsync(worker,
            Action(SyncActionTypes.ShiftStart, now.AddHours(-6), place), Action(SyncActionTypes.ShiftEnd, now.AddHours(-4)),
            Action(SyncActionTypes.ShiftStart, now.AddHours(-8), place), Action(SyncActionTypes.ShiftEnd, now.AddHours(-2)));

        Assert.All(result.Results, r => Assert.Equal("applied", r.Status));
        Assert.Equal(240, result.Changed.WorkShifts.Sum(s => s.WorkedMinutes));
    }

    [Fact]
    public async Task An_impossible_coordinate_does_not_break_the_timesheet()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, true);
        var (_, worker) = await company.AddUserAsync("worker");
        await SyncAsync(worker, Action(SyncActionTypes.ShiftStart, DateTime.UtcNow.AddHours(-1),
            new SyncActionData { LocationId = await LocationAsync(company.Client) }));

        // 1e999 у JSON правильне, а в double це вже нескінченність.
        var json = $$"""{"actions":[{"id":"{{Guid.NewGuid()}}","type":"shift.end","occurredAt":"{{DateTime.UtcNow:O}}","data":{"latitude":1e999,"longitude":30},"files":[]}]}""";
        var response = await (await worker.PostAsync("sync",
            new StringContent(json, System.Text.Encoding.UTF8, "application/json"))).ReadAsync<SyncResponseDto>();

        Assert.Equal("applied", response.Results.Single().Status);
        var shift = Assert.Single(await (await company.Client.GetAsync("work-shifts")).ReadAsync<List<WorkShiftDto>>());
        Assert.NotNull(shift.EndedAt);
        Assert.Null(shift.EndLatitude);
    }

    [Fact]
    public async Task An_admin_closes_a_forgotten_shift_and_the_edit_is_logged()
    {
        var company = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(company.Client, ModuleNames.WorkTime, true);
        var (_, worker) = await company.AddUserAsync("worker");
        var location = await LocationAsync(company.Client);
        var start = DateTime.UtcNow.AddHours(-20);

        await SyncAsync(worker, Action(SyncActionTypes.ShiftStart, start, new SyncActionData { LocationId = location }));
        var open = Assert.Single(await (await company.Client.GetAsync("work-shifts")).ReadAsync<List<WorkShiftDto>>());
        Assert.True(open.NeedsReview);

        var noReason = await company.Client.PatchAsJsonAsync($"work-shifts/{open.Id}",
            new CorrectWorkShiftDto(start, start.AddHours(8), ""));
        Assert.Equal(HttpStatusCode.BadRequest, noReason.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await worker.PatchAsJsonAsync($"work-shifts/{open.Id}",
            new CorrectWorkShiftDto(start, start.AddHours(8), "сам"))).StatusCode);

        var closed = await (await company.Client.PatchAsJsonAsync($"work-shifts/{open.Id}",
            new CorrectWorkShiftDto(start, start.AddHours(8), "Забув закрити"))).ReadAsync<WorkShiftDto>();
        Assert.NotNull(closed.EndedAt);
        Assert.Equal(480, closed.WorkedMinutes);
        Assert.False(closed.NeedsReview);

        var edit = Assert.Single(await (await worker.GetAsync($"work-shifts/{open.Id}/edits"))
            .ReadAsync<List<WorkShiftEditDto>>());
        Assert.Equal("Забув закрити", edit.Reason);
        Assert.Null(edit.OldEndedAt);

        var reopen = await company.Client.PatchAsJsonAsync($"work-shifts/{open.Id}",
            new CorrectWorkShiftDto(start, null, "відкрити"));
        Assert.Equal(HttpStatusCode.BadRequest, reopen.StatusCode);

        // Інша компанія цієї зміни не бачить.
        var other = await TestCompany.RegisterAsync(factory);
        await SetModuleAsync(other.Client, ModuleNames.WorkTime, true);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"work-shifts/{open.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.GetAsync($"work-shifts/{open.Id}/edits")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.Client.PatchAsJsonAsync($"work-shifts/{open.Id}",
            new CorrectWorkShiftDto(start, start.AddHours(1), "чужа"))).StatusCode);
    }
}
