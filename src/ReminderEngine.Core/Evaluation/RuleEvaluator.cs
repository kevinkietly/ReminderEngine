using ReminderEngine.Core.Model;

namespace ReminderEngine.Core.Evaluation;

/// <summary>
/// Decides which reminders are due. Pure: the result depends only on the arguments, and it
/// reads no clock, database or network. The caller supplies "now" (the scheduler will take it
/// from an injected <see cref="TimeProvider"/>).
/// </summary>
public sealed class RuleEvaluator
{
    private readonly EvaluatorOptions _options;

    public RuleEvaluator(EvaluatorOptions? options = null)
    {
        _options = options ?? new EvaluatorOptions();
    }

    /// <summary>
    /// Returns every occurrence that is due at <paramref name="now"/>: its rule is enabled, its
    /// fire instant is in the window <c>(now - CatchUpWindow, now]</c>, the owner has an address
    /// on the rule's channel, and its key is not in <paramref name="alreadyFired"/>.
    /// Each key appears at most once. Results are ordered by due time, then rule id, then item id.
    /// </summary>
    /// <param name="rules">Rules to evaluate. Disabled rules are ignored.</param>
    /// <param name="items">Items the rules watch.</param>
    /// <param name="now">The evaluation instant.</param>
    /// <param name="alreadyFired">Keys already recorded by an earlier run; these are never returned again.</param>
    public IReadOnlyList<Occurrence> Evaluate(
        IEnumerable<Rule> rules,
        IEnumerable<Item> items,
        DateTimeOffset now,
        IReadOnlySet<OccurrenceKey>? alreadyFired = null) =>
        EvaluateDetailed(rules, items, now, alreadyFired).Due;

    /// <summary>
    /// Like <see cref="Evaluate"/>, but also reports occurrences that are due and not yet fired
    /// but can't be sent because the owner has no address on the rule's channel. The scheduler
    /// records those in the send log so the gap is visible instead of silent.
    /// </summary>
    public EvaluationResult EvaluateDetailed(
        IEnumerable<Rule> rules,
        IEnumerable<Item> items,
        DateTimeOffset now,
        IReadOnlySet<OccurrenceKey>? alreadyFired = null)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(items);

        var nowUtc = now.ToUniversalTime();
        var windowStart = nowUtc - _options.CatchUpWindow;
        var itemList = items as IReadOnlyCollection<Item> ?? items.ToList();
        var seen = new HashSet<OccurrenceKey>();
        var due = new List<Occurrence>();
        var noAddress = new List<UnsendableOccurrence>();

        foreach (var rule in rules)
        {
            if (!rule.IsEnabled)
            {
                continue;
            }

            foreach (var item in itemList)
            {
                if (rule.Condition.FireDateFor(item) is not { } fireDate)
                {
                    continue;
                }

                var dueAt = ZonedTime.ToUtc(fireDate, rule.SendAt, rule.TimeZone);
                if (dueAt > nowUtc || dueAt <= windowStart)
                {
                    continue;
                }

                var key = new OccurrenceKey(rule.Id, item.Id, fireDate);
                if (alreadyFired?.Contains(key) == true || !seen.Add(key))
                {
                    continue;
                }

                if (item.Owner.AddressFor(rule.Action.Channel) is not { } recipient)
                {
                    noAddress.Add(new UnsendableOccurrence(key, dueAt, rule.Action.Channel));
                    continue;
                }

                due.Add(new Occurrence(key, dueAt, rule.Action.Channel, recipient, rule.Action.Template));
            }
        }

        return new EvaluationResult(
            due.OrderBy(o => o.DueAtUtc).ThenBy(o => o.Key.RuleId).ThenBy(o => o.Key.ItemId).ToList(),
            noAddress.OrderBy(o => o.DueAtUtc).ThenBy(o => o.Key.RuleId).ThenBy(o => o.Key.ItemId).ToList());
    }
}
