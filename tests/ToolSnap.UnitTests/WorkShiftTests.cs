using Domain.Models.Locations;
using Domain.Models.Users;
using Domain.Models.WorkTime;
using Xunit;

namespace ToolSnap.UnitTests;

/// <summary>Години роботи без бази: з них рахують оплату. Їх перевіряє mutation testing (docs/testing.md).</summary>
public class WorkShiftTests
{
    private static readonly DateTime Morning = new(2026, 12, 1, 6, 0, 0, DateTimeKind.Utc);

    private static DateTime At(double hours) => Morning.AddHours(hours);

    private static WorkShift Started() =>
        WorkShift.Start(UserId.New(), LocationId.New(), Morning, 50, 30, WorkShiftSources.Phone, "примітка");

    private static WorkShift Ended(double hours)
    {
        var shift = Started();
        shift.End(At(hours), 51, 31);
        return shift;
    }

    [Fact]
    public void A_shift_remembers_how_it_began_and_ended()
    {
        var shift = Ended(9);

        Assert.Equal((Morning, At(9), 50, 30, 51, 31, "phone", "примітка"), (shift.StartedAt, shift.EndedAt, shift.StartLatitude,
            shift.StartLongitude, shift.EndLatitude, shift.EndLongitude, shift.Source, shift.Note));
        Assert.False(shift.IsOpen);
        Assert.True(Started().IsOpen);
        Assert.Null(shift.EditedAt);
    }

    [Fact]
    public void Breaks_are_not_paid()
    {
        var shift = Started();
        shift.StartBreak(At(3)).End(At(3.5));
        shift.StartBreak(At(6)).End(At(7));
        shift.End(At(9), null, null);

        Assert.Equal(TimeSpan.FromHours(7.5), shift.Worked(At(100)));
    }

    [Fact]
    public void An_open_shift_counts_until_now_and_an_open_break_stops_the_clock()
    {
        var shift = Started();
        Assert.Equal(TimeSpan.FromHours(4), shift.Worked(At(4)));

        shift.StartBreak(At(4));

        Assert.Equal(TimeSpan.FromHours(4), shift.Worked(At(5)));
    }

    [Fact]
    public void Only_the_part_of_a_break_inside_the_shift_is_subtracted()
    {
        var shift = Started();
        shift.StartBreak(At(-1)).End(At(1));
        shift.StartBreak(At(8)).End(At(12));
        shift.StartBreak(At(20)).End(At(21));
        shift.End(At(9), null, null);

        Assert.Equal(TimeSpan.FromHours(7), shift.Worked(At(9)));
    }

    [Fact]
    public void Worked_time_is_never_negative()
    {
        Assert.Equal(TimeSpan.Zero, Started().Worked(At(-1)));
    }

    [Fact]
    public void Ending_the_shift_ends_the_open_break_and_leaves_the_finished_one()
    {
        var shift = Started();
        shift.StartBreak(At(1)).End(At(2));
        var open = shift.StartBreak(At(5));
        Assert.Same(open, shift.OpenBreak);

        shift.End(At(6), null, null);

        Assert.Equal([At(2), At(6)], shift.Breaks.Select(b => b.EndedAt));
        Assert.Null(shift.OpenBreak);
    }

    [Fact]
    public void A_break_cannot_end_before_it_began()
    {
        var pause = WorkBreak.New(Guid.NewGuid(), At(2));

        pause.End(At(1));
        Assert.Equal(At(2), pause.EndedAt);

        pause.End(At(3));
        Assert.Equal(At(3), pause.EndedAt);
    }

    [Fact]
    public void Only_an_open_shift_longer_than_sixteen_hours_needs_a_look()
    {
        Assert.False(Started().NeedsReview(At(16)));
        Assert.True(Started().NeedsReview(At(16.1)));
        Assert.False(Ended(20).NeedsReview(At(30)));
    }

    [Fact]
    public void A_correction_keeps_what_was_before()
    {
        var shift = Started();
        var open = shift.StartBreak(At(3));
        var admin = UserId.New();

        var edit = shift.Correct(At(1), At(8), admin, "забув закрити");

        Assert.Equal((Morning, null, At(1), At(8), admin, "забув закрити"),
            (edit.OldStartedAt, edit.OldEndedAt, edit.NewStartedAt, edit.NewEndedAt, edit.EditedBy, edit.Reason));
        Assert.Equal((At(1), At(8)), (shift.StartedAt, shift.EndedAt));
        Assert.Equal(At(8), open.EndedAt);
        Assert.NotNull(shift.EditedAt);
    }

    [Fact]
    public void Correcting_a_closed_shift_does_not_touch_its_breaks()
    {
        var shift = Started();
        var pause = shift.StartBreak(At(3));
        shift.End(At(4), null, null);

        shift.Correct(Morning, At(9), UserId.New(), "причина");

        Assert.Equal(At(4), pause.EndedAt);
        Assert.Equal(TimeSpan.FromHours(8), shift.Worked(At(9)));
    }

    [Fact]
    public void New_breaks_replace_the_old_ones()
    {
        var shift = Started();
        shift.StartBreak(At(1)).End(At(2));

        shift.ReplaceBreaks([(At(4), At(5)), (At(6), At(6.5))]);
        shift.End(At(8), null, null);

        Assert.Equal([(At(4), At(5)), (At(6), At(6.5))], shift.Breaks.Select(b => (b.StartedAt, b.EndedAt!.Value)));
        Assert.Equal(TimeSpan.FromHours(6.5), shift.Worked(At(8)));
    }
}
