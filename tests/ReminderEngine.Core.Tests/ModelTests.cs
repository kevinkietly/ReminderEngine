using System.Globalization;
using ReminderEngine.Core.Model;
using static ReminderEngine.Core.Tests.TestData;

namespace ReminderEngine.Core.Tests;

public class ConditionTests
{
    private static DateOnly D(string isoDate) => DateOnly.ParseExact(isoDate, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("2027-03-03", 3, "2027-02-28")] // across a month end, non-leap year
    [InlineData("2028-03-02", 2, "2028-02-29")] // lands on a leap day
    [InlineData("2027-01-01", 1, "2026-12-31")] // across a year end
    [InlineData("2027-05-10", 0, "2027-05-10")] // zero offset is the date itself
    public void DaysBeforeDate_SubtractsCalendarDays(string due, int days, string expected)
    {
        var condition = new DaysBeforeDate(DueDate, days);

        Assert.Equal(D(expected), condition.FireDateFor(ItemDue(D(due))));
    }

    [Theory]
    [InlineData("2028-02-28", 1, "2028-02-29")]
    [InlineData("2027-02-28", 1, "2027-03-01")]
    [InlineData("2026-12-31", 1, "2027-01-01")]
    public void DaysAfterDate_AddsCalendarDays(string due, int days, string expected)
    {
        var condition = new DaysAfterDate(DueDate, days);

        Assert.Equal(D(expected), condition.FireDateFor(ItemDue(D(due))));
    }

    [Fact]
    public void DateConditions_ReturnNull_WhenItemLacksTheField()
    {
        var item = ItemWithoutDates();

        Assert.Null(new DaysBeforeDate(DueDate, 3).FireDateFor(item));
        Assert.Null(new DaysAfterDate(DueDate, 3).FireDateFor(item));
    }

    [Fact]
    public void OnFixedDate_IgnoresItemDates()
    {
        var date = new DateOnly(2027, 6, 1);

        Assert.Equal(date, new OnFixedDate(date).FireDateFor(ItemWithoutDates()));
    }

    [Fact]
    public void Conditions_RejectNegativeOffsets()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaysBeforeDate(DueDate, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DaysAfterDate(DueDate, -1));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Conditions_RejectBlankFieldNames(string field)
    {
        Assert.Throws<ArgumentException>(() => new DaysBeforeDate(field, 1));
        Assert.Throws<ArgumentException>(() => new DaysAfterDate(field, 1));
    }

    [Fact]
    public void Conditions_HaveValueEquality()
    {
        Assert.Equal(new DaysBeforeDate(DueDate, 3), new DaysBeforeDate(DueDate, 3));
        Assert.NotEqual<Condition>(new DaysBeforeDate(DueDate, 3), new DaysAfterDate(DueDate, 3));
    }
}

public class RuleTests
{
    [Fact]
    public void Rule_RejectsUnknownTimeZone()
    {
        Assert.Throws<TimeZoneNotFoundException>(() => Rule(new DaysBeforeDate(DueDate, 1), timeZoneId: "Not/AZone"));
    }

    [Fact]
    public void Rule_DefaultsToNineAmAndEnabled()
    {
        var rule = Rule(new DaysBeforeDate(DueDate, 1));

        Assert.Equal(new TimeOnly(9, 0), rule.SendAt);
        Assert.True(rule.IsEnabled);
    }

    [Fact]
    public void ReminderAction_RejectsUnknownChannel()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ReminderAction((Channel)42, "text"));
    }

    [Fact]
    public void ReminderAction_RejectsBlankTemplate()
    {
        Assert.Throws<ArgumentException>(() => new ReminderAction(Channel.Email, " "));
    }

    [Theory]
    [InlineData(Channel.Email, "owner@example.test")]
    [InlineData(Channel.Sms, "+15555550100")]
    public void Contact_AddressFor_PicksTheChannelsAddress(Channel channel, string expected)
    {
        Assert.Equal(expected, Owner.AddressFor(channel));
    }

    [Fact]
    public void Contact_AddressFor_ReturnsNull_WhenMissingOrBlank()
    {
        var contact = new Contact("No phone", Email: "nophone@example.test", Phone: " ");

        Assert.Null(contact.AddressFor(Channel.Sms));
    }
}
