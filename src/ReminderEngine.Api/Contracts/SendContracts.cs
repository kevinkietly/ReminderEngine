namespace ReminderEngine.Api.Contracts;

/// <summary>One row of the sent-messages log.</summary>
public sealed record SendResponse(
    Guid Id,
    Guid RuleId,
    string RuleName,
    Guid ItemId,
    string ItemTitle,
    DateOnly FireDate,
    DateTimeOffset DueAtUtc,
    string Channel,
    string? Recipient,
    string Subject,
    string Body,
    string Status,
    int Attempts,
    string ClaimedBy,
    string? LastError,
    string? ProviderMessageId,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc,
    DateTimeOffset? SentUtc);

/// <summary>One audit log entry.</summary>
public sealed record AuditEntryResponse(
    long Id,
    DateTimeOffset AtUtc,
    string Event,
    Guid? RuleId,
    Guid? ItemId,
    Guid? SendId,
    string? WorkerId,
    string Details);
