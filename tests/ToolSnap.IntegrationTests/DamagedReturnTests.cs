using System.Data;
using Application.Common.Interfaces;
using Application.Entities.ToolAssignments.Commands;
using Application.Entities.ToolAssignments.Exceptions;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using LanguageExt;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Повернення з пошкодженням: позначка в призначенні, борг у відповідальності, фото.
public sealed class DamagedReturnTests : DbTestBase
{
    // Тест уже працює у транзакції, тож обробнику дістається порожня.
    private sealed class NoTransaction : IApplicationDbContext, IDbTransaction
    {
        public Task<IDbTransaction> BeginTransactionAsync(CancellationToken cancellationToken)
            => Task.FromResult<IDbTransaction>(this);

        public IDbConnection? Connection => null;
        public IsolationLevel IsolationLevel => IsolationLevel.Unspecified;
        public void Commit() { }
        public void Rollback() { }
        public void Dispose() { }
        public bool InTransaction => true;
        public Task LockAsync(string name, CancellationToken cancellationToken) => Task.CompletedTask;

        public void ClearTracked() { }
    }

    private sealed class MemoryStorage : IFileStorage
    {
        public IUploads Track() => throw new NotSupportedException();

        public Dictionary<string, byte[]> Files { get; } = [];

        public async Task<Unit> UploadAsync(Stream stream, string fileFullPath, CancellationToken cancellationToken)
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken);
            Files[fileFullPath] = buffer.ToArray();
            return Unit.Default;
        }

        public Task<Unit> DeleteAsync(string fileFullPath, CancellationToken cancellationToken)
        {
            Files.Remove(fileFullPath);
            return Task.FromResult(Unit.Default);
        }

        public Task<byte[]> ReadAsync(string fileFullPath, CancellationToken cancellationToken)
            => Task.FromResult(Files[fileFullPath]);
    }

    private ReturnToolAssignmentsCommandHandler BatchHandler() => new(
        new ToolAssignmentQueries(Context),
        new ToolLiabilityQueries(Context),
        new LocationsQueries(Context),
        new DetectedToolQueries(Context),
        new ToolAssignmentsRepository(Context),
        new ToolLiabilityRepository(Context),
        new ToolTransferRepository(Context),
        new NoTransaction(), null!);

    private AttachToolAssignmentDamagePhotoCommandHandler PhotoHandler(IFileStorage storage) => new(
        new ToolAssignmentQueries(Context),
        new ToolAssignmentsRepository(Context),
        new StoredFileRepository(Context),
        storage,
        new Infrastructure.Services.DamageReportService(Context, null!, null!));

    [Fact]
    public async Task BatchReturn_MarksDamagedItem_AndLeavesItForAdminReview()
    {
        var user = await SeedUserAsync();
        var broken = await SeedTakenToolAsync(user);
        var intact = await SeedTakenToolAsync(user);
        Context.ToolLiabilities.Add(ToolLiability.New(broken.Assignment.Id, user.Id, 100m));
        Context.ToolLiabilities.Add(ToolLiability.New(intact.Assignment.Id, user.Id, 100m));
        await Context.SaveChangesAsync();

        var result = await BatchHandler().Handle(new ReturnToolAssignmentsCommand
        {
            Items =
            [
                new ReturnToolAssignmentsCommandItem
                {
                    ToolAssignmentId = broken.Assignment.Id.Value,
                    LocationId = broken.Location.Id.Value,
                    ReturnedDetectedToolId = broken.Detected.Id.Value,
                    Damaged = true,
                    DamageNote = "  тріснув корпус  "
                },
                new ReturnToolAssignmentsCommandItem
                {
                    ToolAssignmentId = intact.Assignment.Id.Value,
                    LocationId = intact.Location.Id.Value,
                    ReturnedDetectedToolId = intact.Detected.Id.Value
                }
            ]
        }, CancellationToken.None);

        Assert.True(result.IsRight);
        Context.ChangeTracker.Clear();

        var brokenRow = await Context.ToolAssignments.SingleAsync(a => a.Id == broken.Assignment.Id);
        var intactRow = await Context.ToolAssignments.SingleAsync(a => a.Id == intact.Assignment.Id);
        Assert.True(brokenRow.IsDamaged);
        Assert.Equal("тріснув корпус", brokenRow.DamageNote);
        Assert.NotNull(brokenRow.ReturnedAt);
        Assert.False(intactRow.IsDamaged);
        Assert.Null(intactRow.DamageNote);

        var brokenLiability = await Context.ToolLiabilities.SingleAsync(l => l.ToolAssignmentId == broken.Assignment.Id);
        var intactLiability = await Context.ToolLiabilities.SingleAsync(l => l.ToolAssignmentId == intact.Assignment.Id);
        Assert.Equal(ToolLiabilityStatus.DamageReported, brokenLiability.Status);
        Assert.Null(brokenLiability.CompensationAmount);
        Assert.Equal(ToolLiabilityStatus.Returned, intactLiability.Status);
    }

    [Fact]
    public async Task DamagePhoto_IsStoredAndLinkedToDamagedReturn()
    {
        var user = await SeedUserAsync();
        var (assignment, detected, location) = await SeedTakenToolAsync(user);
        assignment.Return(location.Id, detected.Id);
        assignment.MarkDamaged("зламана ручка");
        await Context.SaveChangesAsync();
        var storage = new MemoryStorage();
        byte[] bytes = [1, 2, 3, 4];

        var result = await PhotoHandler(storage).Handle(new AttachToolAssignmentDamagePhotoCommand
        {
            ToolAssignmentId = assignment.Id.Value,
            OriginalName = "damage.jpg",
            ContentType = "image/jpeg",
            FileStream = new MemoryStream(bytes)
        }, CancellationToken.None);

        Assert.True(result.IsRight);
        Context.ChangeTracker.Clear();

        var saved = await new ToolAssignmentQueries(Context).GetByIdAsync(assignment.Id, CancellationToken.None);
        var photo = saved.Match(a => a.DamagePhoto, () => null);
        Assert.NotNull(photo);
        Assert.StartsWith($"damages/{assignment.Id.Value}", photo.StorageKey);
        Assert.Equal(bytes, storage.Files[photo.StorageKey]);
    }

    [Fact]
    public async Task DamagePhoto_IsRejectedForReturnThatIsNotDamaged()
    {
        var user = await SeedUserAsync();
        var (assignment, _, _) = await SeedTakenToolAsync(user);
        var storage = new MemoryStorage();

        var result = await PhotoHandler(storage).Handle(new AttachToolAssignmentDamagePhotoCommand
        {
            ToolAssignmentId = assignment.Id.Value,
            OriginalName = "damage.jpg",
            ContentType = "image/jpeg",
            FileStream = new MemoryStream([1])
        }, CancellationToken.None);

        Assert.True(result.IsLeft);
        result.IfLeft(error => Assert.IsType<ToolAssignmentNotDamagedException>(error));
        Assert.Empty(storage.Files);
    }

    // Карта: де інструмент зараз — видно з останнього призначення.
    [Fact]
    public async Task LatestPerTool_ReturnsOnlyTheNewestAssignmentOfEachTool()
    {
        var user = await SeedUserAsync();
        var (first, detected, location) = await SeedTakenToolAsync(user);
        first.Return(location.Id, detected.Id);
        var second = ToolAssignment.New(detected.Id, first.ToolId, user.Id, location.Id, DateTime.UtcNow.AddMinutes(5));
        Context.ToolAssignments.Add(second);
        await Context.SaveChangesAsync();

        var latest = await new ToolAssignmentQueries(Context).GetLatestPerToolAsync(CancellationToken.None);

        var forTool = Assert.Single(latest, a => a.ToolId == first.ToolId);
        Assert.Equal(second.Id, forTool.Id);
        Assert.Null(forTool.ReturnedAt);
    }
}
