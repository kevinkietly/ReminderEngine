namespace ReminderEngine.Core.Model;

/// <summary>
/// The natural key of an occurrence. One rule fires at most once per item per fire date;
/// the scheduler (milestone 4) backs this with a unique index.
/// </summary>
public readonly record struct OccurrenceKey(Guid RuleId, Guid ItemId, DateOnly FireDate);

/// <summary>One reminder that is due: a rule firing for an item on a date.</summary>
/// <param name="Key">The idempotency key.</param>
/// <param name="DueAtUtc">The instant it became due, in UTC.</param>
/// <param name="Channel">Where to send it.</param>
/// <param name="Recipient">The owner's address on <paramref name="Channel"/>.</param>
/// <param name="Template">The rule's message template.</param>
public sealed record Occurrence(OccurrenceKey Key, DateTimeOffset DueAtUtc, Channel Channel, string Recipient, string Template);
