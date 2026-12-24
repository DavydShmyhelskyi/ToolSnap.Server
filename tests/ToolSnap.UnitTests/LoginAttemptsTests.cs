using Application.Common.Security;
using Xunit;

namespace ToolSnap.UnitTests;

/// <summary>Захист від перебору без бази й мережі. Його перевіряє mutation testing (docs/testing.md).</summary>
public class LoginAttemptsTests
{
    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private readonly Clock _clock = new();

    private LoginAttempts New(int perAddress = 3, int perLogin = 5, int taken = 3) => new(new LoginAttemptSettings
    { MaxFailures = perAddress, MaxFailuresPerLogin = perLogin, MaxTakenLogins = taken, LockoutMinutes = 15 }, _clock);

    private static int Allowed(Func<bool> attempt) => Enumerable.Range(0, 20).Count(_ => attempt());

    [Fact]
    public void After_the_limit_the_login_is_blocked_for_the_window()
    {
        var attempts = New();

        Assert.Equal(3, Allowed(() => attempts.TryBegin("a@b.ua", "1.1.1.1")));
        _clock.Now += TimeSpan.FromMinutes(14.9);
        Assert.False(attempts.TryBegin("a@b.ua", "1.1.1.1"));
        _clock.Now += TimeSpan.FromMinutes(0.2);
        Assert.True(attempts.TryBegin("a@b.ua", "1.1.1.1"));
    }

    [Fact]
    public void Changing_the_address_does_not_help_forever()
    {
        var attempts = New();
        var address = 0;

        Assert.Equal(5, Allowed(() => attempts.TryBegin("a@b.ua", $"1.1.1.{address++}")));
    }

    [Theory]
    [InlineData("A@B.ua")]
    [InlineData("a@b.ua")]
    public void The_same_login_written_differently_is_one_login(string other)
    {
        var attempts = New();
        Allowed(() => attempts.TryBegin("a@b.ua", "1.1.1.1"));

        Assert.False(attempts.TryBegin(other, "1.1.1.1"));
        Assert.True(attempts.TryBegin("c@b.ua", "1.1.1.1"));
    }

    [Fact]
    public void A_phone_in_any_format_is_one_login()
    {
        var attempts = New();
        Allowed(() => attempts.TryBegin("0671234567", null));

        Assert.False(attempts.TryBegin("+380 67 123 45 67", null));
    }

    [Fact]
    public void A_successful_login_starts_the_count_again()
    {
        var attempts = New(perLogin: 3);
        attempts.TryBegin("a@b.ua", "1.1.1.1");
        attempts.TryBegin("a@b.ua", "1.1.1.1");

        attempts.Succeeded("a@b.ua", "1.1.1.1");

        Assert.Equal(3, Allowed(() => attempts.TryBegin("a@b.ua", "1.1.1.1")));
    }

    [Fact]
    public void Answers_about_taken_logins_are_limited_per_person_and_free_ones_do_not_count()
    {
        var attempts = New();
        var (curious, other) = (Guid.NewGuid(), Guid.NewGuid());
        for (var i = 0; i < 10; i++)
        {
            Assert.True(attempts.TryAskIfTaken(curious));
            attempts.WasFree(curious);
        }

        Assert.Equal(3, Allowed(() => attempts.TryAskIfTaken(curious)));
        Assert.True(attempts.TryAskIfTaken(other));
        attempts.WasFree(Guid.NewGuid());
    }

    [Fact]
    public void The_block_is_counted_from_the_attempt_that_used_up_the_limit()
    {
        var attempts = New();
        Allowed(() => attempts.TryBegin("x@b.ua", "1.1.1.1"));
        attempts.TryBegin("a@b.ua", "1.1.1.1");
        attempts.TryBegin("a@b.ua", "1.1.1.1");
        _clock.Now += TimeSpan.FromMinutes(10);
        Assert.True(attempts.TryBegin("a@b.ua", "1.1.1.1"));

        // Від першої спроби минуло 24 хвилини, від останньої дозволеної — 14.
        _clock.Now += TimeSpan.FromMinutes(14);
        Assert.False(attempts.TryBegin("a@b.ua", "1.1.1.1"));
        _clock.Now += TimeSpan.FromMinutes(1.1);
        Assert.Equal(3, Allowed(() => attempts.TryBegin("a@b.ua", "1.1.1.1")));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Old_counters_are_dropped_and_current_blocks_stay(bool byLogin)
    {
        var attempts = New();
        for (var i = 0; i <= 5_000; i++) attempts.TryBegin($"user{i}@b.ua", "1.1.1.1");
        int Kept() => ((System.Collections.ICollection)typeof(LoginAttempts)
            .GetField("_counters", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!
            .GetValue(attempts)!).Count;
        Assert.Equal(10_002, Kept());
        _clock.Now += TimeSpan.FromMinutes(10);
        Allowed(() => attempts.TryBegin("a@b.ua", "2.2.2.2"));
        // Строк ще не минув: чинних блокувань очищення не чіпає.
        Assert.Equal(10_004, Kept());

        _clock.Now += TimeSpan.FromMinutes(6);
        if (byLogin) attempts.TryBegin("b@b.ua", "3.3.3.3");
        else attempts.TryAskIfTaken(Guid.NewGuid());

        Assert.InRange(Kept(), 3, 4);
        Assert.False(attempts.TryBegin("a@b.ua", "2.2.2.2"));
    }
}
