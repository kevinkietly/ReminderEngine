using ReminderEngine.Core.Evaluation;
using static ReminderEngine.Core.Tests.TestData;

namespace ReminderEngine.Core.Tests;

public class ZonedTimeTests
{
    // A made-up zone with North American DST rules: UTC-8 in winter, UTC-7 from the second
    // Sunday of March to the first Sunday of November, switching at 02:00 local. In 2027 that
    // is 2027-03-14 and 2027-11-07. Defined here rather than read from the OS so the tests do
    // not change when real-world rules do (tzdata 2026 moved Vancouver to permanent UTC-7 from
    // November 2026, and build machines pick up tzdata releases at different times).
    private static readonly TimeZoneInfo Pacific = TimeZoneInfo.CreateCustomTimeZone(
        "Test/Pacific",
        TimeSpan.FromHours(-8),
        "Test Pacific",
        "Test Pacific Standard",
        "Test Pacific Daylight",
        [
            TimeZoneInfo.AdjustmentRule.CreateAdjustmentRule(
                DateTime.MinValue.Date,
                DateTime.MaxValue.Date,
                TimeSpan.FromHours(1),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 3, 2, DayOfWeek.Sunday),
                TimeZoneInfo.TransitionTime.CreateFloatingDateRule(new DateTime(1, 1, 1, 2, 0, 0), 11, 1, DayOfWeek.Sunday)),
        ]);

    [Fact]
    public void ToUtc_UsesStandardOffsetInWinter()
    {
        Assert.Equal(Utc(2027, 1, 15, 17), ZonedTime.ToUtc(new DateOnly(2027, 1, 15), new TimeOnly(9, 0), Pacific));
    }

    [Fact]
    public void ToUtc_UsesDaylightOffsetInSummer()
    {
        Assert.Equal(Utc(2027, 7, 15, 16), ZonedTime.ToUtc(new DateOnly(2027, 7, 15), new TimeOnly(9, 0), Pacific));
    }

    [Fact]
    public void ToUtc_KeepsLocalTimeAcrossSpringForward()
    {
        // 09:00 local on both days, so the UTC instants are 23 hours apart, not 24.
        var before = ZonedTime.ToUtc(new DateOnly(2027, 3, 13), new TimeOnly(9, 0), Pacific);
        var after = ZonedTime.ToUtc(new DateOnly(2027, 3, 14), new TimeOnly(9, 0), Pacific);

        Assert.Equal(Utc(2027, 3, 13, 17), before);
        Assert.Equal(Utc(2027, 3, 14, 16), after);
        Assert.Equal(TimeSpan.FromHours(23), after - before);
    }

    [Fact]
    public void ToUtc_MovesSkippedTimeForwardByTheGap()
    {
        // 02:30 does not exist on 2027-03-14; it becomes 03:30 PDT.
        Assert.Equal(Utc(2027, 3, 14, 10, 30), ZonedTime.ToUtc(new DateOnly(2027, 3, 14), new TimeOnly(2, 30), Pacific));
    }

    [Fact]
    public void ToUtc_UsesFirstOccurrenceOfRepeatedTime()
    {
        // 01:30 happens twice on 2027-11-07; the first is 01:30 PDT.
        Assert.Equal(Utc(2027, 11, 7, 8, 30), ZonedTime.ToUtc(new DateOnly(2027, 11, 7), new TimeOnly(1, 30), Pacific));
    }

    [Fact]
    public void ToUtc_HandlesZonesAheadOfUtc()
    {
        var tokyo = TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo");

        Assert.Equal(Utc(2027, 5, 10, 0), ZonedTime.ToUtc(new DateOnly(2027, 5, 10), new TimeOnly(9, 0), tokyo));
    }
}
