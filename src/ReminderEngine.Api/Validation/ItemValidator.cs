using System.Text.RegularExpressions;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Validation;

/// <summary>Checks an <see cref="ItemRequest"/> and builds the entity from a valid one.</summary>
public static partial class ItemValidator
{
    public const int MaxDates = 20;

    public static Dictionary<string, string[]> Validate(ItemRequest? request)
    {
        var errors = new ValidationErrors();
        if (request is null)
        {
            errors.Add("body", "An item is required.");
            return errors.ToDictionary();
        }

        errors.RequireText("title", request.Title, ReminderDbContext.NameMaxLength);

        if (request.Owner is null)
        {
            errors.Add("owner", "An owner is required.");
        }
        else
        {
            errors.RequireText("owner.name", request.Owner.Name, ReminderDbContext.NameMaxLength);
            if (request.Owner.Email is { } email
                && (email.Length > ReminderDbContext.EmailMaxLength || !EmailPattern().IsMatch(email)))
            {
                errors.Add("owner.email", "Email must look like name@example.com.");
            }

            if (request.Owner.Phone is { } phone && !E164Pattern().IsMatch(phone))
            {
                errors.Add("owner.phone", "Phone must be in E.164 form, for example +15555550100.");
            }
        }

        if (request.Dates is { } dates)
        {
            if (dates.Count > MaxDates)
            {
                errors.Add("dates", $"An item can have at most {MaxDates} dates.");
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var field in dates.Keys)
            {
                errors.RequireFieldName($"dates.{field}", field);

                // SQL Server compares the key case-insensitively, so DueDate and dueDate would clash.
                if (!seen.Add(field))
                {
                    errors.Add($"dates.{field}", "Date field names must differ by more than letter case.");
                }
            }
        }

        return errors.ToDictionary();
    }

    public static ItemEntity ToEntity(ItemRequest request, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(request);
        var item = new ItemEntity
        {
            Title = request.Title!.Trim(),
            OwnerName = request.Owner!.Name!.Trim(),
            OwnerEmail = request.Owner.Email,
            OwnerPhone = request.Owner.Phone,
            CreatedUtc = now,
        };

        foreach (var (field, date) in request.Dates ?? new Dictionary<string, DateOnly>())
        {
            item.Dates.Add(new ItemDateEntity { Field = field, Date = date });
        }

        return item;
    }

    // Deliberately loose: one @, something on each side, a dot in the domain, no spaces.
    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"^\+[1-9][0-9]{6,14}$")]
    private static partial Regex E164Pattern();
}
