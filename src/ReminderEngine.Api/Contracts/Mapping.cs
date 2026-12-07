using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Contracts;

public static class Mapping
{
    public static RuleResponse ToResponse(this RuleEntity rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return new RuleResponse(
            rule.Id,
            rule.Name,
            rule.IsEnabled,
            rule.TimeZoneId,
            rule.SendAt,
            new ConditionResponse(rule.ConditionType.ToString(), rule.ConditionField, rule.ConditionDays, rule.ConditionDate),
            new ActionResponse(rule.Channel.ToString(), rule.Template),
            rule.CreatedUtc,
            rule.UpdatedUtc);
    }

    public static ItemResponse ToResponse(this ItemEntity item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return new ItemResponse(
            item.Id,
            item.Title,
            new OwnerResponse(item.OwnerName, item.OwnerEmail, item.OwnerPhone),
            item.Dates.OrderBy(d => d.Field, StringComparer.Ordinal).ToDictionary(d => d.Field, d => d.Date),
            item.CreatedUtc);
    }
}
