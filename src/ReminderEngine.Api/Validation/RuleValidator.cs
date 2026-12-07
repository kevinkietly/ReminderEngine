using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Validation;

/// <summary>
/// Checks a <see cref="RuleRequest"/> and, if it is valid, copies it onto a <see cref="RuleEntity"/>.
/// Errors are keyed by JSON path (for example <c>condition.days</c>) for a 400 ValidationProblem.
/// </summary>
public static class RuleValidator
{
    /// <summary>Upper bound on day offsets: about ten years, which catches typos like 3650000.</summary>
    public const int MaxDays = 3650;

    public static Dictionary<string, string[]> Validate(RuleRequest? request)
    {
        var errors = new ValidationErrors();
        if (request is null)
        {
            errors.Add("body", "A rule is required.");
            return errors.ToDictionary();
        }

        errors.RequireText("name", request.Name, ReminderDbContext.NameMaxLength);

        if (string.IsNullOrWhiteSpace(request.TimeZoneId))
        {
            errors.Add("timeZoneId", "A time zone is required, for example 'America/Vancouver'.");
        }
        else if (request.TimeZoneId.Length > ReminderDbContext.TimeZoneIdMaxLength
                 || !TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZoneId, out _))
        {
            errors.Add("timeZoneId", $"'{request.TimeZoneId}' is not a known time zone. Use an IANA id such as 'America/Vancouver'.");
        }

        ValidateCondition(request.Condition, errors);
        ValidateAction(request.Action, errors);
        return errors.ToDictionary();
    }

    /// <summary>Copies a request that <see cref="Validate"/> accepted onto <paramref name="rule"/>.</summary>
    public static void Apply(RuleRequest request, RuleEntity rule)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(rule);

        var condition = request.Condition!;
        var type = ParseConditionType(condition.Type)!.Value;
        var usesField = type != ConditionType.OnFixedDate;

        rule.Name = request.Name!.Trim();
        rule.IsEnabled = request.IsEnabled;
        rule.TimeZoneId = request.TimeZoneId!;
        rule.SendAt = request.SendAt ?? Rule.DefaultSendAt;
        rule.ConditionType = type;
        rule.ConditionField = usesField ? condition.Field : null;
        rule.ConditionDays = usesField ? condition.Days : null;
        rule.ConditionDate = usesField ? null : condition.Date;
        rule.Channel = ParseChannel(request.Action!.Channel)!.Value;
        rule.Template = request.Action.Template!.Trim();
    }

    private static void ValidateCondition(ConditionRequest? condition, ValidationErrors errors)
    {
        if (condition is null)
        {
            errors.Add("condition", "A condition is required.");
            return;
        }

        switch (ParseConditionType(condition.Type))
        {
            case null:
                errors.Add("condition.type", "Condition type must be one of: DaysBeforeDate, DaysAfterDate, OnFixedDate.");
                break;

            case ConditionType.DaysBeforeDate or ConditionType.DaysAfterDate:
                errors.RequireFieldName("condition.field", condition.Field);
                if (condition.Days is not { } days)
                {
                    errors.Add("condition.days", "Days is required for this condition type.");
                }
                else if (days is < 0 or > MaxDays)
                {
                    errors.Add("condition.days", $"Days must be between 0 and {MaxDays}.");
                }

                if (condition.Date is not null)
                {
                    errors.Add("condition.date", "Date is only used by OnFixedDate conditions.");
                }

                break;

            case ConditionType.OnFixedDate:
                if (condition.Date is null)
                {
                    errors.Add("condition.date", "Date is required for OnFixedDate conditions.");
                }

                if (condition.Field is not null || condition.Days is not null)
                {
                    errors.Add("condition", "OnFixedDate conditions take a date only, not a field or days.");
                }

                break;
        }
    }

    private static void ValidateAction(ActionRequest? action, ValidationErrors errors)
    {
        if (action is null)
        {
            errors.Add("action", "An action is required.");
            return;
        }

        if (ParseChannel(action.Channel) is null)
        {
            errors.Add("action.channel", "Channel must be one of: Email, Sms.");
        }

        errors.RequireText("action.template", action.Template, ReminderDbContext.TemplateMaxLength);
    }

    private static ConditionType? ParseConditionType(string? value) =>
        ParseName<ConditionType>(value);

    private static Channel? ParseChannel(string? value) =>
        ParseName<Channel>(value);

    /// <summary>Case-insensitive enum parse that accepts names only, never numbers like "1".</summary>
    private static T? ParseName<T>(string? value)
        where T : struct, Enum
    {
        foreach (var name in Enum.GetNames<T>())
        {
            if (string.Equals(name, value?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return Enum.Parse<T>(name);
            }
        }

        return null;
    }
}
