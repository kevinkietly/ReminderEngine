namespace ReminderEngine.Api.Data;

/// <summary>What an audit entry records. Stored as text.</summary>
public enum AuditEvent
{
    /// <summary>A worker claimed a new occurrence and is about to send it.</summary>
    SendClaimed,

    /// <summary>A worker claimed a failed send to try it again.</summary>
    RetryClaimed,

    SendSucceeded,

    /// <summary>A transient failure; it will be retried.</summary>
    SendWillRetry,

    SendFailed,

    /// <summary>Another run or worker had already claimed this occurrence, so this one skipped it.</summary>
    DuplicateSkipped,

    DryRunRecorded,

    NoAddressRecorded,

    /// <summary>Summary of a run that did something. Idle runs write nothing.</summary>
    RunCompleted,

    RunFailed,

    RuleEnabled,

    RuleDisabled,

    RuleDeleted,

    ItemDeleted,

    /// <summary>A claim's lease ran out before its result was saved; this worker reclaimed it to send again.</summary>
    ClaimRecovered,

    /// <summary>A claim's lease ran out and it can't be sent again (attempts used up, too late, or the rule or item was deleted).</summary>
    ClaimAbandoned,

    /// <summary>A worker finished a send after its lease had run out and another worker had reclaimed the row, so its result was not saved.</summary>
    StaleResultIgnored,
}

/// <summary>The <c>AuditEntries</c> table: an append-only record of scheduler decisions and rule changes.</summary>
public sealed class AuditEntryEntity
{
    public long Id { get; set; }

    public DateTimeOffset AtUtc { get; set; }

    public AuditEvent Event { get; set; }

    public Guid? RuleId { get; set; }

    public Guid? ItemId { get; set; }

    public Guid? SendId { get; set; }

    /// <summary>The scheduler worker that wrote it, or <c>null</c> for API actions.</summary>
    public string? WorkerId { get; set; }

    public required string Details { get; set; }
}
