using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Validation;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Validation;

/// <summary>Fast checks of the rule validator, no database needed.</summary>
public class RuleValidatorTests
{
    private static RuleRequest Valid(
        ConditionRequest? condition = null,
        ActionRequest? action = null,
        string? name = "Due soon",
        string? timeZoneId = "America/Los_Angeles") =>
        new(
            name,
            condition ?? new ConditionRequest("DaysBeforeDate", "DueDate", 3),
            action ?? new ActionRequest("Email", "Reminder"),
            timeZoneId);

    [Fact]
    public void Validate_ValidRule_HasNoErrors()
    {
        Assert.Empty(RuleValidator.Validate(Valid()));
    }

    [Theory]
    [InlineData("DaysBeforeDate")]
    [InlineData("daysafterdate")]
    public void Validate_FieldConditionTypes_AcceptedCaseInsensitively(string type)
    {
        Assert.Empty(RuleValidator.Validate(Valid(condition: new ConditionRequest(type, "DueDate", 0))));
    }

    [Fact]
    public void Validate_OnFixedDateWithDate_HasNoErrors()
    {
        var request = Valid(condition: new ConditionRequest("OnFixedDate", Date: new DateOnly(2026, 3, 31)));
        Assert.Empty(RuleValidator.Validate(request));
    }

    [Fact]
    public void Validate_NullBody_IsRejected()
    {
        Assert.Contains("body", RuleValidator.Validate(null).Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("WhenItRains")]
    [InlineData("1")]
    public void Validate_UnknownConditionType_IsRejected(string? type)
    {
        var errors = RuleValidator.Validate(Valid(condition: new ConditionRequest(type, "DueDate", 3)));
        Assert.Contains("condition.type", errors.Keys);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(RuleValidator.MaxDays + 1)]
    public void Validate_DaysOutOfRange_IsRejected(int days)
    {
        var errors = RuleValidator.Validate(Valid(condition: new ConditionRequest("DaysBeforeDate", "DueDate", days)));
        Assert.Contains("condition.days", errors.Keys);
    }

    [Fact]
    public void Validate_DaysMissing_IsRejected()
    {
        var errors = RuleValidator.Validate(Valid(condition: new ConditionRequest("DaysAfterDate", "DueDate")));
        Assert.Contains("condition.days", errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("Due Date")]
    [InlineData("1stDate")]
    [InlineData("Due-Date")]
    public void Validate_BadFieldName_IsRejected(string? field)
    {
        var errors = RuleValidator.Validate(Valid(condition: new ConditionRequest("DaysBeforeDate", field, 3)));
        Assert.Contains("condition.field", errors.Keys);
    }

    [Fact]
    public void Validate_DateOnFieldCondition_IsRejected()
    {
        var errors = RuleValidator.Validate(
            Valid(condition: new ConditionRequest("DaysBeforeDate", "DueDate", 3, new DateOnly(2026, 1, 1))));
        Assert.Contains("condition.date", errors.Keys);
    }

    [Fact]
    public void Validate_OnFixedDateWithoutDate_IsRejected()
    {
        var errors = RuleValidator.Validate(Valid(condition: new ConditionRequest("OnFixedDate")));
        Assert.Contains("condition.date", errors.Keys);
    }

    [Fact]
    public void Validate_OnFixedDateWithFieldAndDays_IsRejected()
    {
        var errors = RuleValidator.Validate(
            Valid(condition: new ConditionRequest("OnFixedDate", "DueDate", 3, new DateOnly(2026, 1, 1))));
        Assert.Contains("condition", errors.Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Mars/Olympus_Mons")]
    [InlineData("UTC+7")]
    public void Validate_UnknownTimeZone_IsRejected(string? timeZoneId)
    {
        Assert.Contains("timeZoneId", RuleValidator.Validate(Valid(timeZoneId: timeZoneId)).Keys);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Pigeon")]
    [InlineData("0")]
    public void Validate_UnknownChannel_IsRejected(string? channel)
    {
        var errors = RuleValidator.Validate(Valid(action: new ActionRequest(channel, "Reminder")));
        Assert.Contains("action.channel", errors.Keys);
    }

    [Fact]
    public void Validate_TemplateTooLong_IsRejected()
    {
        var template = new string('x', ReminderDbContext.TemplateMaxLength + 1);
        var errors = RuleValidator.Validate(Valid(action: new ActionRequest("Sms", template)));
        Assert.Contains("action.template", errors.Keys);
    }

    [Fact]
    public void Validate_EmptyName_IsRejected()
    {
        Assert.Contains("name", RuleValidator.Validate(Valid(name: "  ")).Keys);
    }

    [Fact]
    public void Validate_EverythingMissing_ReportsEachProblem()
    {
        var errors = RuleValidator.Validate(new RuleRequest(null, null, null, null));
        Assert.Equal(["action", "condition", "name", "timeZoneId"], errors.Keys.Order());
    }

    [Fact]
    public void Apply_OnFixedDate_ClearsFieldAndDays()
    {
        var rule = new RuleEntity
        {
            Name = "Old",
            TimeZoneId = "UTC",
            Template = "Old",
            ConditionType = ConditionType.DaysBeforeDate,
            ConditionField = "DueDate",
            ConditionDays = 3,
        };

        RuleValidator.Apply(Valid(condition: new ConditionRequest("onFixedDate", Date: new DateOnly(2026, 3, 31))), rule);

        Assert.Equal(ConditionType.OnFixedDate, rule.ConditionType);
        Assert.Null(rule.ConditionField);
        Assert.Null(rule.ConditionDays);
        Assert.Equal(new DateOnly(2026, 3, 31), rule.ConditionDate);
        Assert.Equal(Rule.DefaultSendAt, rule.SendAt);
    }
}
