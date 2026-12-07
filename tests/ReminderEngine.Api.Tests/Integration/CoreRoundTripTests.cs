using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Tests.Infrastructure;
using ReminderEngine.Core.Evaluation;

namespace ReminderEngine.Api.Tests.Integration;

/// <summary>Rows saved through the API load back as Core rules and items the evaluator understands.</summary>
public class CoreRoundTripTests(SqlServerFixture sqlServer) : ApiTestBase(sqlServer)
{
    [Fact]
    public async Task StoredRuleAndItem_EvaluateToOneOccurrence()
    {
        var rule = await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule()));
        var item = await ReadAsync<ItemResponse>(await Client.PostAsJsonAsync("/api/items", Requests.CertificateItem()));

        await using var db = Factory.CreateDbContext();
        var rules = (await db.Rules.ToListAsync()).ConvertAll(r => r.ToCore());
        var items = (await db.Items.ToListAsync()).ConvertAll(i => i.ToCore());

        // Due 2026-03-05, 3 days before is 2026-03-02 at 09:00 Los Angeles (PST, UTC-8) = 17:00 UTC.
        var now = new DateTimeOffset(2026, 3, 2, 17, 0, 0, TimeSpan.Zero);
        var occurrence = Assert.Single(new RuleEvaluator().Evaluate(rules, items, now));

        Assert.Equal(rule.Id, occurrence.Key.RuleId);
        Assert.Equal(item.Id, occurrence.Key.ItemId);
        Assert.Equal(new DateOnly(2026, 3, 2), occurrence.Key.FireDate);
        Assert.Equal("owner@example.com", occurrence.Recipient);
    }
}
