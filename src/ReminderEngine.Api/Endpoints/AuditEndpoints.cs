using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Endpoints;

public static class AuditEndpoints
{
    /// <summary><c>GET /api/audit</c>: scheduler decisions and rule changes, newest first. Read-only.</summary>
    public static IEndpointRouteBuilder MapAuditEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/audit", ListAsync).WithTags("Audit");
        return app;
    }

    private static async Task<Results<Ok<List<AuditEntryResponse>>, ValidationProblem>> ListAsync(
        ReminderDbContext db, CancellationToken ct, int? limit = null)
    {
        if (SendEndpoints.LimitError(limit) is { } error)
        {
            return error;
        }

        var entries = await db.AuditEntries.AsNoTracking()
            .OrderByDescending(a => a.Id)
            .Take(limit ?? SendEndpoints.DefaultLimit)
            .Select(a => new AuditEntryResponse(a.Id, a.AtUtc, a.Event.ToString(), a.RuleId, a.ItemId, a.SendId, a.WorkerId, a.Details))
            .ToListAsync(ct);
        return TypedResults.Ok(entries);
    }
}
