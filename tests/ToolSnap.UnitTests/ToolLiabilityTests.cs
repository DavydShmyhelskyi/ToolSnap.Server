using Domain.Models.Files;
using Domain.Models.ToolAssignments;
using Domain.Models.ToolLiabilities;
using Domain.Models.Users;
using Xunit;

namespace ToolSnap.UnitTests;

/// <summary>
/// Правила боргу без бази. Їх перевіряє mutation testing (docs/testing.md): кожну зміну в правилі має
/// помітити хоча б один із цих тестів.
/// </summary>
public class ToolLiabilityTests
{
    private const decimal Price = 1000m;

    private static ToolLiability Issued()
        => ToolLiability.New(ToolAssignmentId.New(), UserId.New(), Price);

    private static ToolLiabilityClaim AddClaim(ToolLiability liability)
    {
        var claim = ToolLiabilityClaim.New(liability.Id, StoredFileId.New(), "  сплачено  ");
        liability.Claims.Add(claim);
        return claim;
    }

    private static void AssertOpen(ToolLiability liability, ToolLiabilityStatus status, decimal? amount, string? note)
    {
        Assert.Equal((status, amount, note, null),
            (liability.Status, liability.CompensationAmount, liability.Note, liability.ClosedAt));
        Assert.True(liability.IsOpen);
        // Боргом є лише підтверджене пошкодження чи втрата: ні видача, ні сам репорт — ні.
        Assert.Equal(status is ToolLiabilityStatus.Damaged or ToolLiabilityStatus.Lost, liability.IsDebt);
    }

    private static void AssertClosed(ToolLiability liability, ToolLiabilityStatus status, decimal? amount, string? note)
    {
        Assert.Equal((status, amount, note), (liability.Status, liability.CompensationAmount, liability.Note));
        Assert.False(liability.IsOpen);
        Assert.False(liability.IsDebt);
        Assert.NotNull(liability.ClosedAt);
        Assert.InRange(liability.ClosedAt.Value, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
    }

    [Fact]
    public void An_issued_tool_is_not_a_debt()
    {
        var liability = Issued();

        AssertOpen(liability, ToolLiabilityStatus.Open, null, null);
        Assert.Equal(Price, liability.PriceAtAssignment);
        Assert.Null(liability.PendingClaim);
        Assert.Null(liability.LatestClaim);
    }

    [Fact]
    public void Reported_damage_has_no_amount_until_the_admin_decides()
    {
        var liability = Issued();
        liability.MarkDamaged(300, "стара сума");
        liability.WriteOff(null);

        liability.ReportDamage("  тріщина  ");

        AssertOpen(liability, ToolLiabilityStatus.DamageReported, null, "тріщина");
    }

    [Fact]
    public void A_report_without_a_note_is_accepted()
    {
        var liability = Issued();
        liability.ReportDamage(null);
        AssertOpen(liability, ToolLiabilityStatus.DamageReported, null, null);
    }

    [Theory]
    [InlineData(null, "тріщина")]
    [InlineData("не підтверджено", "не підтверджено")]
    public void Rejected_damage_leaves_no_debt(string? note, string expected)
    {
        var liability = Issued();
        liability.ReportDamage("тріщина");

        liability.RejectDamage(note);

        AssertClosed(liability, ToolLiabilityStatus.Returned, null, expected);
    }

    [Theory]
    [InlineData(null, 1000)]
    [InlineData(250, 250)]
    [InlineData(0, 0)]
    public void Damage_and_loss_stay_open_with_the_given_amount_or_the_price(int? given, int expected)
    {
        var damaged = Issued();
        damaged.CloseAsReturned();
        damaged.MarkDamaged(given, "зламано");
        AssertOpen(damaged, ToolLiabilityStatus.Damaged, expected, "зламано");

        var lost = Issued();
        lost.CloseAsReturned();
        lost.MarkLost(given, "загублено");
        AssertOpen(lost, ToolLiabilityStatus.Lost, expected, "загублено");
    }

    [Theory]
    [InlineData(ToolLiabilityStatus.Lost)]
    [InlineData(ToolLiabilityStatus.Damaged)]
    public void A_debt_added_by_the_admin_keeps_its_kind(ToolLiabilityStatus status)
        => AssertOpen(ToolLiability.NewDebt(ToolAssignmentId.New(), UserId.New(), Price, status, 40, "n"),
            status, 40, "n");

    [Fact]
    public void Editing_changes_only_the_amount_and_the_note()
    {
        var liability = Issued();
        liability.MarkLost(100, "було");
        liability.Edit(70, "стало");
        AssertOpen(liability, ToolLiabilityStatus.Lost, 70, "стало");
    }

    [Fact]
    public void A_cancelled_debt_returns_to_a_plain_issue()
    {
        var liability = Issued();
        liability.MarkDamaged(100, "помилка");
        liability.WriteOff(null);
        liability.RevertToOpen();
        AssertOpen(liability, ToolLiabilityStatus.Open, null, null);
    }

    [Fact]
    public void Return_transfer_and_cancellation_close_the_record()
    {
        var returned = Issued();
        returned.CloseAsReturned();
        AssertClosed(returned, ToolLiabilityStatus.Returned, null, null);

        var transferred = Issued();
        transferred.CloseAsTransferred();
        AssertClosed(transferred, ToolLiabilityStatus.Transferred, null, null);

        var cancelled = Issued();
        cancelled.MarkDamaged(100, "сума має зникнути");
        cancelled.CloseAsCancelled();
        AssertClosed(cancelled, ToolLiabilityStatus.Cancelled, null, "сума має зникнути");
    }

    [Theory]
    [InlineData(50, 200, 50)]
    [InlineData(null, 200, 200)]
    [InlineData(null, null, 1000)]
    public void Compensation_takes_the_paid_amount_then_the_debt_then_the_price(int? paid, int? debt, int expected)
    {
        var liability = Issued();
        if (debt is not null) liability.MarkDamaged(debt, "борг");

        liability.Compensate(paid, null);

        AssertClosed(liability, ToolLiabilityStatus.Compensated, expected, debt is null ? null : "борг");
    }

    [Fact]
    public void Compensation_and_write_off_replace_the_note_only_when_given()
    {
        var paid = Issued();
        paid.MarkDamaged(1, "було");
        paid.Compensate(1, "сплачено");
        Assert.Equal("сплачено", paid.Note);

        var written = Issued();
        written.MarkDamaged(1, "було");
        written.WriteOff(null);
        AssertClosed(written, ToolLiabilityStatus.WrittenOff, 1, "було");
        written.WriteOff("списано");
        Assert.Equal("списано", written.Note);
    }

    [Fact]
    public void Closing_the_debt_accepts_only_the_waiting_claim()
    {
        foreach (var close in new Action<ToolLiability>[] { l => l.Compensate(null, null), l => l.WriteOff(null) })
        {
            var liability = Issued();
            liability.MarkDamaged(null, null);
            var rejected = AddClaim(liability);
            rejected.Reject("нечітко");
            var waiting = AddClaim(liability);
            Assert.Same(waiting, liability.PendingClaim);

            close(liability);

            Assert.Equal(ToolLiabilityClaimStatus.Rejected, rejected.Status);
            Assert.Equal("нечітко", rejected.ResolutionNote);
            Assert.Equal(ToolLiabilityClaimStatus.Accepted, waiting.Status);
            Assert.Null(waiting.ResolutionNote);
            Assert.NotNull(waiting.ResolvedAt);
            Assert.Null(liability.PendingClaim);
        }
    }

    [Fact]
    public void A_claim_starts_waiting_and_the_latest_one_is_shown()
    {
        var liability = Issued();
        var first = AddClaim(liability);
        Thread.Sleep(20);
        var second = AddClaim(liability);

        Assert.True(first.IsPending);
        Assert.Equal("сплачено", first.Description);
        Assert.Null(first.ResolvedAt);
        Assert.Same(second, liability.LatestClaim);
    }
}
