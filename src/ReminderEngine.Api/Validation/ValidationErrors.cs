using System.Text.RegularExpressions;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Validation;

/// <summary>Collects error messages per field, in the shape <c>Results.ValidationProblem</c> takes.</summary>
internal sealed partial class ValidationErrors
{
    private readonly Dictionary<string, List<string>> _errors = new(StringComparer.Ordinal);

    public void Add(string key, string message)
    {
        if (!_errors.TryGetValue(key, out var messages))
        {
            messages = [];
            _errors[key] = messages;
        }

        messages.Add(message);
    }

    public void RequireText(string key, string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(key, "This field is required.");
        }
        else if (value.Trim().Length > maxLength)
        {
            Add(key, $"Must be at most {maxLength} characters.");
        }
    }

    /// <summary>Date field names such as <c>DueDate</c>: a letter, then letters or digits.</summary>
    public void RequireFieldName(string key, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            Add(key, "A date field name is required, for example 'DueDate'.");
        }
        else if (!FieldNamePattern().IsMatch(value))
        {
            Add(key, $"Field names start with a letter and use letters and digits only, at most {ReminderDbContext.FieldMaxLength} characters.");
        }
    }

    public Dictionary<string, string[]> ToDictionary() =>
        _errors.ToDictionary(e => e.Key, e => e.Value.ToArray(), StringComparer.Ordinal);

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9]{0,63}$")]
    private static partial Regex FieldNamePattern();
}
