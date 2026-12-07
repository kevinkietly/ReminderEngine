using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Validation;

namespace ReminderEngine.Api.Endpoints;

public static class RuleEndpoints
{
    public static IEndpointRouteBuilder MapRuleEndpoints(this IEndpointRouteBuilder app)
    {
        var rules = app.MapGroup("/api/rules").WithTags("Rules");

        rules.MapGet("/", ListAsync);
        rules.MapGet("/{id:guid}", GetAsync).WithName("GetRule");
        rules.MapPost("/", CreateAsync);
        rules.MapPut("/{id:guid}", UpdateAsync);
        rules.MapPost("/{id:guid}/enable", (Guid id, ReminderDbContext db, TimeProvider clock, CancellationToken ct) =>
            SetEnabledAsync(id, true, db, clock, ct));
        rules.MapPost("/{id:guid}/disable", (Guid id, ReminderDbContext db, TimeProvider clock, CancellationToken ct) =>
            SetEnabledAsync(id, false, db, clock, ct));
        rules.MapDelete("/{id:guid}", DeleteAsync);

        return app;
    }

    private static async Task<Ok<List<RuleResponse>>> ListAsync(ReminderDbContext db, CancellationToken ct)
    {
        var rules = await db.Rules.AsNoTracking()
            .OrderBy(r => r.CreatedUtc).ThenBy(r => r.Id)
            .ToListAsync(ct);
        return TypedResults.Ok(rules.ConvertAll(r => r.ToResponse()));
    }

    private static async Task<Results<Ok<RuleResponse>, NotFound>> GetAsync(Guid id, ReminderDbContext db, CancellationToken ct)
    {
        var rule = await db.Rules.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        return rule is null ? TypedResults.NotFound() : TypedResults.Ok(rule.ToResponse());
    }

    private static async Task<Results<CreatedAtRoute<RuleResponse>, ValidationProblem>> CreateAsync(
        RuleRequest? request, ReminderDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = RuleValidator.Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var now = clock.GetUtcNow();
        var rule = new RuleEntity { Name = "", TimeZoneId = "", Template = "", CreatedUtc = now, UpdatedUtc = now };
        RuleValidator.Apply(request!, rule);
        db.Rules.Add(rule);
        await db.SaveChangesAsync(ct);

        return TypedResults.CreatedAtRoute(rule.ToResponse(), "GetRule", new { id = rule.Id });
    }

    private static async Task<Results<Ok<RuleResponse>, NotFound, ValidationProblem>> UpdateAsync(
        Guid id, RuleRequest? request, ReminderDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var errors = RuleValidator.Validate(request);
        if (errors.Count > 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var rule = await db.Rules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null)
        {
            return TypedResults.NotFound();
        }

        RuleValidator.Apply(request!, rule);
        rule.UpdatedUtc = clock.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.Ok(rule.ToResponse());
    }

    /// <summary>
    /// Soft-deletes a rule: it disappears from the API and stops firing, but its row stays so the send
    /// log and audit log still name it. Deleting a deleted rule is a no-op success, like enable/disable.
    /// </summary>
    private static async Task<Results<NoContent, NotFound>> DeleteAsync(
        Guid id, ReminderDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var rule = await db.Rules.IgnoreQueryFilters().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null)
        {
            return TypedResults.NotFound();
        }

        if (rule.DeletedUtc is null)
        {
            var now = clock.GetUtcNow();
            rule.DeletedUtc = now;
            rule.UpdatedUtc = now;
            db.AuditEntries.Add(new AuditEntryEntity
            {
                AtUtc = now,
                Event = AuditEvent.RuleDeleted,
                RuleId = rule.Id,
                Details = $"Rule '{rule.Name}' deleted.",
            });

            await SendCleanup.SaveDeletionAsync(db, db.Sends.Where(s => s.RuleId == id), "rule", now, ct);
        }

        return TypedResults.NoContent();
    }

    private static async Task<Results<Ok<RuleResponse>, NotFound>> SetEnabledAsync(
        Guid id, bool enabled, ReminderDbContext db, TimeProvider clock, CancellationToken ct)
    {
        var rule = await db.Rules.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (rule is null)
        {
            return TypedResults.NotFound();
        }

        // Enabling an enabled rule is a no-op success, so clients can retry safely.
        if (rule.IsEnabled != enabled)
        {
            rule.IsEnabled = enabled;
            rule.UpdatedUtc = clock.GetUtcNow();
            db.AuditEntries.Add(new AuditEntryEntity
            {
                AtUtc = rule.UpdatedUtc,
                Event = enabled ? AuditEvent.RuleEnabled : AuditEvent.RuleDisabled,
                RuleId = rule.Id,
                Details = $"Rule '{rule.Name}' {(enabled ? "enabled" : "disabled")}.",
            });
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(rule.ToResponse());
    }
}
