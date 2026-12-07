using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Data;

/// <summary>Which <see cref="Condition"/> subtype a stored rule uses. Stored as text.</summary>
public enum ConditionType
{
    DaysBeforeDate,
    DaysAfterDate,
    OnFixedDate,
}

/// <summary>
/// The <c>Rules</c> table. The condition is flattened into columns: <see cref="ConditionType"/>
/// says which of <see cref="ConditionField"/>, <see cref="ConditionDays"/> and
/// <see cref="ConditionDate"/> are set, and a CHECK constraint enforces it.
/// </summary>
public sealed class RuleEntity
{
    public Guid Id { get; set; }

    public required string Name { get; set; }

    public bool IsEnabled { get; set; }

    public required string TimeZoneId { get; set; }

    public TimeOnly SendAt { get; set; }

    public ConditionType ConditionType { get; set; }

    public string? ConditionField { get; set; }

    public int? ConditionDays { get; set; }

    public DateOnly? ConditionDate { get; set; }

    public Channel Channel { get; set; }

    public required string Template { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    /// <summary>When the rule was deleted. Deleted rules are hidden by a query filter but kept, so the send log still names them.</summary>
    public DateTimeOffset? DeletedUtc { get; set; }

    /// <summary>Builds the pure Core rule the evaluator works with.</summary>
    public Rule ToCore()
    {
        Condition condition = ConditionType switch
        {
            ConditionType.DaysBeforeDate => new DaysBeforeDate(ConditionField!, ConditionDays!.Value),
            ConditionType.DaysAfterDate => new DaysAfterDate(ConditionField!, ConditionDays!.Value),
            ConditionType.OnFixedDate => new OnFixedDate(ConditionDate!.Value),
            _ => throw new InvalidOperationException($"Unknown condition type {ConditionType}."),
        };

        return new Rule(Id, Name, condition, new ReminderAction(Channel, Template), TimeZoneId, SendAt, IsEnabled);
    }
}
