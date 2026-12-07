using System.Collections.ObjectModel;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Data;

/// <summary>The <c>Items</c> table: a synthetic record that rules watch, with its owner inline.</summary>
public sealed class ItemEntity
{
    public Guid Id { get; set; }

    public required string Title { get; set; }

    public required string OwnerName { get; set; }

    public string? OwnerEmail { get; set; }

    public string? OwnerPhone { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    /// <summary>When the item was deleted. Deleted items are hidden by a query filter but kept, so the send log still names them.</summary>
    public DateTimeOffset? DeletedUtc { get; set; }

    /// <summary>Named dates such as <c>DueDate</c>, one row each in <c>ItemDates</c>.</summary>
    public Collection<ItemDateEntity> Dates { get; } = [];

    /// <summary>Builds the pure Core item the evaluator works with.</summary>
    public Item ToCore() => new(
        Id,
        Title,
        new Contact(OwnerName, OwnerEmail, OwnerPhone),
        Dates.ToDictionary(d => d.Field, d => d.Date, StringComparer.Ordinal));
}

/// <summary>The <c>ItemDates</c> table: one named date of an item. Key is (ItemId, Field).</summary>
public sealed class ItemDateEntity
{
    public Guid ItemId { get; set; }

    public required string Field { get; set; }

    public DateOnly Date { get; set; }
}
