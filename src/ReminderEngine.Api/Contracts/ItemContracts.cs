namespace ReminderEngine.Api.Contracts;

/// <summary>Body of <c>POST /api/items</c>.</summary>
public sealed record ItemRequest(string? Title, OwnerRequest? Owner, IReadOnlyDictionary<string, DateOnly>? Dates = null);

/// <summary>An owner needs a name; email and phone (E.164, for example <c>+15550100</c>) are optional.</summary>
public sealed record OwnerRequest(string? Name, string? Email = null, string? Phone = null);

public sealed record ItemResponse(
    Guid Id,
    string Title,
    OwnerResponse Owner,
    IReadOnlyDictionary<string, DateOnly> Dates,
    DateTimeOffset CreatedUtc);

public sealed record OwnerResponse(string Name, string? Email, string? Phone);
