namespace ReminderEngine.Core.Model;

/// <summary>"When <see cref="Condition"/>, do <see cref="Action"/>", evaluated in <see cref="TimeZone"/>.</summary>
public sealed record Rule
{
    /// <summary>Local time of day reminders are sent when a rule does not say otherwise.</summary>
    public static readonly TimeOnly DefaultSendAt = new(9, 0);

    /// <param name="id">Stable identifier.</param>
    /// <param name="name">Human-readable name.</param>
    /// <param name="condition">When the rule fires.</param>
    /// <param name="action">What it does.</param>
    /// <param name="timeZoneId">IANA time zone id, for example <c>America/Vancouver</c>.</param>
    /// <param name="sendAt">Local time of day to send on the fire date. Defaults to <see cref="DefaultSendAt"/>.</param>
    /// <param name="isEnabled">Disabled rules never fire.</param>
    public Rule(
        Guid id,
        string name,
        Condition condition,
        ReminderAction action,
        string timeZoneId,
        TimeOnly? sendAt = null,
        bool isEnabled = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(condition);
        ArgumentNullException.ThrowIfNull(action);
        ArgumentException.ThrowIfNullOrWhiteSpace(timeZoneId);

        Id = id;
        Name = name;
        Condition = condition;
        Action = action;
        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
        SendAt = sendAt ?? DefaultSendAt;
        IsEnabled = isEnabled;
    }

    public Guid Id { get; }

    public string Name { get; }

    public Condition Condition { get; }

    public ReminderAction Action { get; }

    public TimeZoneInfo TimeZone { get; }

    public TimeOnly SendAt { get; }

    public bool IsEnabled { get; init; }
}
