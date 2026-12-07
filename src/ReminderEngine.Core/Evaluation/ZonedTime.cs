namespace ReminderEngine.Core.Evaluation;

/// <summary>Turns a wall-clock date and time in a time zone into a single UTC instant.</summary>
public static class ZonedTime
{
    /// <summary>
    /// Converts <paramref name="date"/> at <paramref name="time"/> in <paramref name="zone"/> to UTC.
    /// Daylight-saving transitions are resolved the way a person would expect:
    /// <list type="bullet">
    ///   <item>A time skipped by a spring-forward gap moves forward by the gap (02:30 becomes 03:30).</item>
    ///   <item>A time repeated by a fall-back overlap uses its first occurrence (the earlier instant).</item>
    /// </list>
    /// </summary>
    public static DateTimeOffset ToUtc(DateOnly date, TimeOnly time, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);

        var local = date.ToDateTime(time, DateTimeKind.Unspecified);
        TimeSpan offset;

        if (zone.IsInvalidTime(local))
        {
            // Skipped wall time: apply the offset in force before the gap, which lands
            // the same distance past the transition as the requested time was.
            offset = zone.GetUtcOffset(local.AddDays(-1));
        }
        else if (zone.IsAmbiguousTime(local))
        {
            // Repeated wall time: the larger offset gives the earlier UTC instant.
            offset = zone.GetAmbiguousTimeOffsets(local).Max();
        }
        else
        {
            offset = zone.GetUtcOffset(local);
        }

        return new DateTimeOffset(local.Ticks - offset.Ticks, TimeSpan.Zero);
    }
}
