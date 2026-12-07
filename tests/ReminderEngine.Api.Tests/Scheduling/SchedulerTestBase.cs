using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

/// <summary>Helpers for scheduler tests: arrange rules and items through the API, then read the tables back.</summary>
public abstract class SchedulerTestBase(SqlServerFixture sqlServer) : ApiTestBase(sqlServer)
{
    // The factory clock starts at 2026-03-02 17:00 UTC. The due-soon rule fires 3 days before an item's
    // DueDate at 09:00 Los Angeles (PST, UTC-8) = 17:00 UTC, so an item due 2026-03-05 is due right now.
    protected static readonly DateOnly DueNow = new(2026, 3, 5);

    protected async Task<RuleResponse> CreateRuleAsync(object? request = null) =>
        await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", request ?? Requests.DueSoonRule()));

    protected async Task<ItemResponse> CreateItemAsync(
        string title = "Renew test certificate", DateOnly? dueDate = null, string? email = "owner@example.com", string? phone = "+15555550100") =>
        await ReadAsync<ItemResponse>(await Client.PostAsJsonAsync("/api/items", new
        {
            title,
            owner = new { name = "Test Owner", email, phone },
            dates = new Dictionary<string, string> { ["DueDate"] = (dueDate ?? DueNow).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) },
        }));

    protected async Task<List<SendEntity>> SendsAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.Sends.AsNoTracking().OrderBy(s => s.CreatedUtc).ToListAsync();
    }

    protected async Task<List<AuditEvent>> AuditEventsAsync()
    {
        await using var db = Factory.CreateDbContext();
        return await db.AuditEntries.AsNoTracking().OrderBy(a => a.Id).Select(a => a.Event).ToListAsync();
    }
}
