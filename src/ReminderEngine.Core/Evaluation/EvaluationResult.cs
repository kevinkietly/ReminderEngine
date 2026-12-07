using ReminderEngine.Core.Model;

namespace ReminderEngine.Core.Evaluation;

/// <summary>The outcome of one evaluation.</summary>
/// <param name="Due">Occurrences to send now.</param>
/// <param name="NoAddress">Occurrences that are due but whose owner has no address on the rule's channel.</param>
public sealed record EvaluationResult(IReadOnlyList<Occurrence> Due, IReadOnlyList<UnsendableOccurrence> NoAddress);

/// <summary>An occurrence that is due but can't be delivered because the owner has no address on <paramref name="Channel"/>.</summary>
public sealed record UnsendableOccurrence(OccurrenceKey Key, DateTimeOffset DueAtUtc, Channel Channel);
