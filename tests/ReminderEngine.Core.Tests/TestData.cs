using ReminderEngine.Core.Model;

namespace ReminderEngine.Core.Tests;

/// <summary>Synthetic test data. Nothing here refers to a real person or system.</summary>
internal static class TestData
{
    public const string Vancouver = "America/Vancouver";
    public const string DueDate = "DueDate";

    public static readonly Guid RuleId = Guid.Parse("00000000-0000-0000-0000-00000000a001");
    public static readonly Guid ItemId = Guid.Parse("00000000-0000-0000-0000-00000000b001");

    public static readonly Contact Owner = new("Test Owner", "owner@example.test", "+15555550100");

    public static Item ItemDue(DateOnly dueDate, Guid? id = null, Contact? owner = null) =>
        new(id ?? ItemId, "Renew test certificate", owner ?? Owner, new Dictionary<string, DateOnly> { [DueDate] = dueDate });

    public static Item ItemWithoutDates(Guid? id = null) =>
        new(id ?? ItemId, "Item with no dates", Owner, new Dictionary<string, DateOnly>());

    public static Rule Rule(
        Condition condition,
        Channel channel = Channel.Email,
        string timeZoneId = Vancouver,
        TimeOnly? sendAt = null,
        bool isEnabled = true,
        Guid? id = null) =>
        new(id ?? RuleId, "Test rule", condition, new ReminderAction(channel, "Reminder: item due soon"), timeZoneId, sendAt, isEnabled);

    public static DateTimeOffset Utc(int year, int month, int day, int hour = 0, int minute = 0) =>
        new(year, month, day, hour, minute, 0, TimeSpan.Zero);
}
