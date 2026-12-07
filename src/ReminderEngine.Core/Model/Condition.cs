namespace ReminderEngine.Core.Model;

/// <summary>
/// When a rule fires for an item. Each condition maps an item to at most one calendar
/// date (in the rule's time zone); the rule's <see cref="Rule.SendAt"/> turns that into an instant.
/// </summary>
public abstract record Condition
{
    private protected Condition()
    {
    }

    /// <summary>The local date this condition fires on for <paramref name="item"/>, or <c>null</c> if it never does.</summary>
    public abstract DateOnly? FireDateFor(Item item);
}

/// <summary>Fires <see cref="Days"/> days before the item's date field <see cref="Field"/>.</summary>
public sealed record DaysBeforeDate : Condition
{
    public DaysBeforeDate(string field, int days)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        Field = field;
        Days = days;
    }

    public string Field { get; }

    public int Days { get; }

    public override DateOnly? FireDateFor(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.DateFor(Field)?.AddDays(-Days);
    }
}

/// <summary>Fires <see cref="Days"/> days after the item's date field <see cref="Field"/> (an overdue reminder).</summary>
public sealed record DaysAfterDate : Condition
{
    public DaysAfterDate(string field, int days)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(field);
        ArgumentOutOfRangeException.ThrowIfNegative(days);
        Field = field;
        Days = days;
    }

    public string Field { get; }

    public int Days { get; }

    public override DateOnly? FireDateFor(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.DateFor(Field)?.AddDays(Days);
    }
}

/// <summary>Fires on one fixed calendar date for every item the rule sees.</summary>
public sealed record OnFixedDate(DateOnly Date) : Condition
{
    public override DateOnly? FireDateFor(Item item) => Date;
}
