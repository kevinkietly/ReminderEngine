using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Data;

/// <summary>Where a reminder is in its life. Stored as text.</summary>
public enum SendStatus
{
    /// <summary>
    /// A worker has claimed it and is sending it now. If that worker stops mid-send, the claim's lease
    /// (<see cref="SendEntity.LeaseExpiresUtc"/>) runs out and a later run recovers it.
    /// </summary>
    Claimed,

    /// <summary>The notifier accepted it.</summary>
    Sent,

    /// <summary>A transient failure; a later run will try again (up to the attempt limit).</summary>
    WillRetry,

    /// <summary>A permanent failure, or transient failures used up every attempt.</summary>
    Failed,

    /// <summary>Recorded in dry-run mode; nothing was sent.</summary>
    DryRun,

    /// <summary>Due, but the owner has no address on the rule's channel.</summary>
    NoAddress,
}

/// <summary>
/// The <c>Sends</c> table: one row per occurrence, which is both the send log and the idempotency
/// record. The unique index on (RuleId, ItemId, FireDate) is what guarantees a reminder is claimed once.
/// </summary>
public sealed class SendEntity
{
    public Guid Id { get; set; }

    public Guid RuleId { get; set; }

    public Guid ItemId { get; set; }

    public DateOnly FireDate { get; set; }

    public DateTimeOffset DueAtUtc { get; set; }

    public Channel Channel { get; set; }

    /// <summary>Email address or phone number; <c>null</c> when <see cref="Status"/> is <see cref="SendStatus.NoAddress"/>.</summary>
    public string? Recipient { get; set; }

    public required string Subject { get; set; }

    public required string Body { get; set; }

    public SendStatus Status { get; set; }

    /// <summary>How many times a notifier has been called for this row.</summary>
    public int Attempts { get; set; }

    /// <summary>The worker that made the latest claim.</summary>
    public required string ClaimedBy { get; set; }

    /// <summary>
    /// While <see cref="Status"/> is <see cref="SendStatus.Claimed"/>: when the claim's lease runs out.
    /// Until then the claiming worker owns the send; after it, the scheduler treats that worker as gone
    /// and another run may reclaim the row and send it again.
    /// </summary>
    public DateTimeOffset? LeaseExpiresUtc { get; set; }

    public string? LastError { get; set; }

    /// <summary>The provider's id for the message (for example a Twilio message SID).</summary>
    public string? ProviderMessageId { get; set; }

    public DateTimeOffset CreatedUtc { get; set; }

    public DateTimeOffset UpdatedUtc { get; set; }

    public DateTimeOffset? SentUtc { get; set; }

    public OccurrenceKey Key => new(RuleId, ItemId, FireDate);
}
