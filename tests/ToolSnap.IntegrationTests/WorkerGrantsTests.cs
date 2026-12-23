using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ToolSnap.IntegrationTests;

/// <summary>
/// Окремим сервісам вистачає прав із <c>deploy/db/grants.sql</c>: інакше в docker compose робота
/// тихо не завершувалась би, хоча в API (власник схеми) усе працює.
/// </summary>
public class WorkerGrantsTests : DbTestBase
{
    private static string Grants()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "deploy", "db")))
            folder = folder.Parent;
        return File.ReadAllText(Path.Combine(folder!.FullName, "deploy", "db", "grants.sql"));
    }

    // Ролі живуть лише в транзакції тесту.
    private async Task BecomeAsync(string role)
    {
        await Context.Database.ExecuteSqlRawAsync(
            "CREATE ROLE toolsnap_notifications; CREATE ROLE toolsnap_detection;" + Grants());
#pragma warning disable EF1002
        await Context.Database.ExecuteSqlRawAsync($"SET LOCAL ROLE {role}");
#pragma warning restore EF1002
        Context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task Detection_reads_what_a_job_and_its_push_need()
    {
        var user = await SeedUserAsync();
        await BecomeAsync("toolsnap_detection");

        Assert.Equal("uk", await new UserLanguage(Context).OfAsync(user.Id, default));
        await new BrandQueries(Context).GetAllAsync(default);
        await new ModelQueries(Context).GetAllAsync(default);
        await new ToolTypeQueries(Context).GetAllAsync(default);
        await new DetectionJobs(Context).GetAsync(Guid.NewGuid(), default);
        Assert.Empty(await new DetectionJobs(Context).ClaimAsync(
            DateTime.UtcNow.AddYears(-5), 1, 1, TimeSpan.FromMinutes(1), default));
        await new PhotoForDetectionQueries(Context).GetByPhotoSessionIdAsync(
            new Domain.Models.PhotoSessions.PhotoSessionId(Guid.NewGuid()), default);
        // Результат і push «готово» зберігаються разом.
        Assert.True(await new NotificationOutbox(Context).EnqueueNotBeforeAsync(user.Id, "detection_ready",
            $"grants-{Guid.NewGuid():N}", null, "т", "т", "/x", DateTime.UtcNow, default));
        await Assert.ThrowsAnyAsync<Exception>(() => new UsersQueries(Context).GetByIdAsync(user.Id, default));
    }

    [Fact]
    public async Task Notifications_read_the_recipient()
    {
        var user = await SeedUserAsync();
        await BecomeAsync("toolsnap_notifications");

        Assert.True((await new UsersQueries(Context).GetByIdAsync(user.Id, default)).IsSome);
        Assert.False(await new ToolAssignmentQueries(Context).IsReminderActualAsync(
            new Domain.Models.ToolAssignments.ToolAssignmentId(Guid.NewGuid()), user.Id, "deadline", default));
        await new NotificationOutbox(Context).ClaimDueAsync(DateTime.UtcNow.AddYears(-5), 1, TimeSpan.FromMinutes(1), default);
        await new DetectionJobs(Context).ReadAsync(Guid.NewGuid(), default);
        await new UserDevicesRepository(Context).ActiveAsync(user.Id, DateTime.UtcNow, TimeSpan.FromDays(30), default);
    }
}
