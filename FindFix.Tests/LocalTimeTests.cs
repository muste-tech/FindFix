using FindFix;

namespace FindFix.Tests;

public class LocalTimeTests
{
    [Fact]
    public void FromUtc_AddsOneHour()
    {
        var utc = new DateTime(2026, 12, 9, 8, 30, 0, DateTimeKind.Utc);

        var local = LocalTime.FromUtc(utc);

        Assert.Equal(new DateTime(2026, 12, 9, 9, 30, 0), local);
    }

    [Fact]
    public void FromUtc_TreatsUnspecifiedKindAsUtc()
    {
        var unspecified = new DateTime(2026, 12, 9, 23, 30, 0, DateTimeKind.Unspecified);

        var local = LocalTime.FromUtc(unspecified);

        // 23:30 UTC on the 9th is 00:30 on the 10th in WAT
        Assert.Equal(new DateTime(2026, 12, 10, 0, 30, 0), local);
    }

    [Fact]
    public void Format_UsesBritishDayMonthOrder()
    {
        var utc = new DateTime(2026, 10, 3, 9, 0, 0, DateTimeKind.Utc);

        Assert.Equal("03 Oct 2026", LocalTime.Format(utc));
    }

    [Fact]
    public void Format_Nullable_UsesFallback()
    {
        DateTime? nothing = null;

        Assert.Equal("None", LocalTime.Format(nothing));
        Assert.Equal("n/a", LocalTime.Format(nothing, fallback: "n/a"));
    }

    [Fact]
    public void Relative_SaysTodayAndYesterday()
    {
        var now = DateTime.UtcNow;

        Assert.Equal("Today", LocalTime.Relative(now));
        Assert.Equal("Yesterday", LocalTime.Relative(now.AddDays(-1)));
    }

    [Fact]
    public void Relative_UsesDayNameWithinAWeek()
    {
        var threeDaysAgo = DateTime.UtcNow.AddDays(-3);

        var text = LocalTime.Relative(threeDaysAgo);

        Assert.Contains(text, new[] { "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday", "Sunday" });
    }

    [Fact]
    public void Relative_FallsBackToDateForOlderItems()
    {
        var old = new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc);

        Assert.Equal("15 Jan 2026", LocalTime.Relative(old));
    }
}
