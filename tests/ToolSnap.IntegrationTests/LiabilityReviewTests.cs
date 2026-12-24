using Application.Common.Interfaces;
using Application.Entities.ToolLiabilities.Commands;
using Application.Entities.ToolLiabilities.Exceptions;
using Domain.Models.ToolLiabilities;
using Domain.Models.Users;
using Infrastructure.Persistence.Queries;
using Infrastructure.Persistence.Repositories;
using LanguageExt;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ToolSnap.IntegrationTests;

// Борг за пошкодження: рішення адміністратора, заявка про відшкодування, видалення.
public sealed class LiabilityReviewTests : DbTestBase
{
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

    private readonly MemoryStorage _storage = new();

    private ToolLiabilityQueries Queries => new(Context);
    private ToolLiabilityRepository Repository => new(Context);

    private async Task<(User User, ToolLiability Liability)> SeedLiabilityAsync(Action<ToolLiability>? prepare = null)
    {
        var user = await SeedUserAsync();
        var (assignment, detected, location) = await SeedTakenToolAsync(user);
        assignment.Return(location.Id, detected.Id);
        var liability = ToolLiability.New(assignment.Id, user.Id, 100m);
        prepare?.Invoke(liability);
        Context.ToolLiabilities.Add(liability);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return (user, liability);
    }

    private async Task<ToolLiability> ReloadAsync(ToolLiabilityId id)
    {
        Context.ChangeTracker.Clear();
        var found = await Queries.GetByIdAsync(id, CancellationToken.None);
        return found.Match(l => l, () => throw new InvalidOperationException("liability is gone"));
    }

    private Task<Either<ToolLiabilityException, ToolLiability>> SubmitAsync(ToolLiabilityId id)
    {
        Context.ChangeTracker.Clear();
        return new SubmitToolLiabilityClaimCommandHandler(
            Queries, Repository, new StoredFileRepository(Context), _storage).Handle(
            new SubmitToolLiabilityClaimCommand
            {
                ToolLiabilityId = id.Value,
                Description = "  оплатив через банк  ",
                OriginalName = "receipt.pdf",
                ContentType = "application/pdf",
                FileStream = new MemoryStream([1, 2, 3])
            }, CancellationToken.None);
    }

    [Fact]
    public async Task ReportedDamage_IsNotADebt_UntilAdminSetsAmount()
    {
        var (user, liability) = await SeedLiabilityAsync(l => l.ReportDamage("тріснув корпус"));

        var before = await Queries.GetWorkerDebtStatsAsync(user.Id, CancellationToken.None);
        Assert.Equal(0, before.Count);
        Assert.Empty(await Queries.GetConfirmedByWorkerAsync(user.Id, CancellationToken.None));

        Context.ChangeTracker.Clear();
        var approved = await new MarkToolLiabilityDamagedCommandHandler(Queries, Repository).Handle(
            new MarkToolLiabilityDamagedCommand { ToolLiabilityId = liability.Id.Value, CompensationAmount = 40m },
            CancellationToken.None);

        Assert.True(approved.IsRight);
        var after = await Queries.GetWorkerDebtStatsAsync(user.Id, CancellationToken.None);
        Assert.Equal((40m, 1), after);
        Assert.Single(await Queries.GetConfirmedByWorkerAsync(user.Id, CancellationToken.None));
    }

    [Fact]
    public async Task RejectedDamage_ClosesTheRecordWithoutDebt()
    {
        var (_, liability) = await SeedLiabilityAsync(l => l.ReportDamage(null));

        var result = await new RejectToolLiabilityDamageCommandHandler(Queries, Repository).Handle(
            new RejectToolLiabilityDamageCommand { ToolLiabilityId = liability.Id.Value },
            CancellationToken.None);

        Assert.True(result.IsRight);
        var saved = await ReloadAsync(liability.Id);
        Assert.Equal(ToolLiabilityStatus.Returned, saved.Status);
        Assert.False(saved.IsOpen);
    }

    [Fact]
    public async Task Claim_IsAcceptedOnlyForDebt_AndOnlyOneAtATime()
    {
        var (_, pending) = await SeedLiabilityAsync(l => l.ReportDamage(null));
        var notDebt = await SubmitAsync(pending.Id);
        notDebt.IfRight(_ => Assert.Fail("a claim on an unconfirmed damage must fail"));
        notDebt.IfLeft(e => Assert.IsType<ToolLiabilityNotDebtException>(e));

        var (_, debt) = await SeedLiabilityAsync(l => l.MarkDamaged(40m, null));
        Assert.True((await SubmitAsync(debt.Id)).IsRight);

        var second = await SubmitAsync(debt.Id);
        second.IfRight(_ => Assert.Fail("a second pending claim must fail"));
        second.IfLeft(e => Assert.IsType<ToolLiabilityClaimAlreadyPendingException>(e));

        var saved = await ReloadAsync(debt.Id);
        Assert.Equal("оплатив через банк", saved.PendingClaim!.Description);
        Assert.Equal("receipt.pdf", saved.PendingClaim.Receipt!.OriginalName);
    }

    [Fact]
    public async Task RejectedClaim_CanBeSentAgain_AndCompensationAcceptsIt()
    {
        var (_, debt) = await SeedLiabilityAsync(l => l.MarkDamaged(40m, null));
        await SubmitAsync(debt.Id);

        Context.ChangeTracker.Clear();
        var rejected = await new RejectToolLiabilityClaimCommandHandler(Queries, Repository).Handle(
            new RejectToolLiabilityClaimCommand { ToolLiabilityId = debt.Id.Value, Note = "нечитабельно" },
            CancellationToken.None);
        Assert.True(rejected.IsRight);
        Assert.True((await SubmitAsync(debt.Id)).IsRight);

        Context.ChangeTracker.Clear();
        var paid = await new CompensateToolLiabilityCommandHandler(Queries, Repository).Handle(
            new CompensateToolLiabilityCommand { ToolLiabilityId = debt.Id.Value },
            CancellationToken.None);

        Assert.True(paid.IsRight);
        var saved = await ReloadAsync(debt.Id);
        Assert.Equal(ToolLiabilityStatus.Compensated, saved.Status);
        Assert.Null(saved.PendingClaim);
        Assert.Equal(ToolLiabilityClaimStatus.Accepted, saved.LatestClaim!.Status);
        Assert.Equal(2, saved.Claims.Count);
    }

    [Fact]
    public async Task Delete_RemovesTheDebtWithItsReceipts()
    {
        var (_, debt) = await SeedLiabilityAsync(l => l.MarkDamaged(40m, null));
        await SubmitAsync(debt.Id);

        Context.ChangeTracker.Clear();
        var result = await new DeleteToolLiabilityCommandHandler(
            Queries, Repository, new StoredFileRepository(Context), _storage).Handle(
            new DeleteToolLiabilityCommand { ToolLiabilityId = debt.Id.Value },
            CancellationToken.None);

        Assert.True(result.IsRight);
        Assert.False(await Context.ToolLiabilities.AnyAsync(l => l.Id == debt.Id));
        Assert.False(await Context.ToolLiabilityClaims.AnyAsync(c => c.ToolLiabilityId == debt.Id));
        Assert.Empty(_storage.Files);
    }

    [Fact]
    public async Task Create_AddsDebtForReturnedTool_AndRefusesASecondOpenRecord()
    {
        var (_, closed) = await SeedLiabilityAsync(l => l.CloseAsReturned());
        var handler = new CreateToolLiabilityCommandHandler(
            Queries, Repository, new ToolAssignmentQueries(Context), new ToolsQueries(Context));
        var command = new CreateToolLiabilityCommand
        {
            ToolAssignmentId = closed.ToolAssignmentId.Value,
            CompensationAmount = 25m
        };

        var first = await handler.Handle(command, CancellationToken.None);
        Context.ChangeTracker.Clear();
        var second = await handler.Handle(command, CancellationToken.None);

        Assert.True(first.IsRight);
        first.IfRight(l => Assert.True(l.IsDebt));
        second.IfRight(_ => Assert.Fail("a second open record must fail"));
        second.IfLeft(e => Assert.IsType<ToolLiabilityAlreadyOpenException>(e));
    }
}
