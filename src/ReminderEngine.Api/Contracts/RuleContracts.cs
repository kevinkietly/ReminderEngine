namespace ReminderEngine.Api.Contracts;

// Requests use strings and nullable values so that a wrong or missing value comes back as a clear,
// per-field validation error instead of a generic "could not read the request body" failure.

/// <summary>Body of <c>POST /api/rules</c> and <c>PUT /api/rules/{id}</c>.</summary>
public sealed record RuleRequest(
    string? Name,
    ConditionRequest? Condition,
    ActionRequest? Action,
    string? TimeZoneId,
    TimeOnly? SendAt = null,
    bool IsEnabled = true);

/// <summary>
/// <c>type</c> is <c>DaysBeforeDate</c> or <c>DaysAfterDate</c> (with <c>field</c> and <c>days</c>),
/// or <c>OnFixedDate</c> (with <c>date</c>).
/// </summary>
public sealed record ConditionRequest(string? Type, string? Field = null, int? Days = null, DateOnly? Date = null);

/// <summary><c>channel</c> is <c>Email</c> or <c>Sms</c>.</summary>
public sealed record ActionRequest(string? Channel, string? Template);

public sealed record RuleResponse(
    Guid Id,
    string Name,
    bool IsEnabled,
    string TimeZoneId,
    TimeOnly SendAt,
    ConditionResponse Condition,
    ActionResponse Action,
    DateTimeOffset CreatedUtc,
    DateTimeOffset UpdatedUtc);

public sealed record ConditionResponse(string Type, string? Field, int? Days, DateOnly? Date);

public sealed record ActionResponse(string Channel, string Template);
