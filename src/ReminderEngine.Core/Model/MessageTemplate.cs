using System.Globalization;
using System.Text.RegularExpressions;

namespace ReminderEngine.Core.Model;

/// <summary>
/// Fills a rule's message template for one item. Supported placeholders (case-insensitive):
/// <c>{title}</c>, <c>{owner}</c> and <c>{fireDate}</c> (ISO date, for example 2027-05-10).
/// Unknown placeholders are left as written, so a typo shows up in the message instead of failing the send.
/// </summary>
public static partial class MessageTemplate
{
    /// <summary>The placeholders <see cref="Render"/> understands.</summary>
    public static readonly IReadOnlyList<string> Placeholders = ["{title}", "{owner}", "{fireDate}"];

    public static string Render(string template, Item item, DateOnly fireDate)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(item);

        return PlaceholderPattern().Replace(template, match => match.Groups[1].Value.ToUpperInvariant() switch
        {
            "TITLE" => item.Title,
            "OWNER" => item.Owner.Name,
            "FIREDATE" => fireDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            _ => match.Value,
        });
    }

    [GeneratedRegex(@"\{([A-Za-z]+)\}")]
    private static partial Regex PlaceholderPattern();
}
