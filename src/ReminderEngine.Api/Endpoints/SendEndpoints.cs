using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Endpoints;

public static class SendEndpoints
{
    public const int DefaultLimit = 100;
    public const int MaxLimit = 500;

    /// <summary><c>GET /api/sends</c>: the sent-messages log, newest first.</summary>
    public static IEndpointRouteBuilder MapSendEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/sends", ListAsync).WithTags("Sends");
        return app;
    }

    private static async Task<Results<Ok<List<SendResponse>>, ValidationProblem>> ListAsync(
        ReminderDbContext db, CancellationToken ct, int? limit = null)
    {
        if (LimitError(limit) is { } error)
        {
            return error;
        }

        var sends = await (
                // The log keeps sends for deleted rules and items, so look past the soft-delete filter.
                from s in db.Sends.AsNoTracking()
                join r in db.Rules.IgnoreQueryFilters() on s.RuleId equals r.Id
                join i in db.Items.IgnoreQueryFilters() on s.ItemId equals i.Id
                orderby s.CreatedUtc descending, s.Id descending
                select new SendResponse(
                    s.Id, s.RuleId, r.Name, s.ItemId, i.Title, s.FireDate, s.DueAtUtc, s.Channel.ToString(), s.Recipient,
                    s.Subject, s.Body, s.Status.ToString(), s.Attempts, s.ClaimedBy, s.LastError, s.ProviderMessageId,
                    s.CreatedUtc, s.UpdatedUtc, s.SentUtc))
            .Take(limit ?? DefaultLimit)
            .ToListAsync(ct);
        return TypedResults.Ok(sends);
    }

    internal static ValidationProblem? LimitError(int? limit) =>
        limit is < 1 or > MaxLimit
            ? TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["limit"] = [$"Limit must be between 1 and {MaxLimit}."],
            })
            : null;
}
