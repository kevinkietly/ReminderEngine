namespace ReminderEngine.Core.Model;

/// <summary>
/// A record that rules watch, such as "Renew test certificate". Dates are named fields
/// (for example <c>DueDate</c>) so a rule can say which one it is about.
/// </summary>
/// <param name="Id">Stable identifier.</param>
/// <param name="Title">Human-readable title.</param>
/// <param name="Owner">Who reminders about this item go to.</param>
/// <param name="Dates">Named calendar dates. A field may be absent.</param>
public sealed record Item(Guid Id, string Title, Contact Owner, IReadOnlyDictionary<string, DateOnly> Dates)
{
    /// <summary>The value of the date field <paramref name="field"/>, or <c>null</c> if the item has none.</summary>
    public DateOnly? DateFor(string field) => Dates.TryGetValue(field, out var date) ? date : null;
}
