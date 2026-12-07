using System.Net;
using System.Net.Http.Json;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Tests.Infrastructure;
using ReminderEngine.Api.Tests.Scheduling;

namespace ReminderEngine.Api.Tests.Integration;

public class SendsAndAuditApiTests(SqlServerFixture sqlServer) : SchedulerTestBase(sqlServer)
{
    [Fact]
    public async Task Sends_IsEmptyBeforeAnyRun()
    {
        Assert.Empty(await Client.GetFromJsonAsync<List<SendResponse>>("/api/sends") ?? []);
    }

    [Fact]
    public async Task Sends_ShowsEachReminder_NewestFirst_WithRuleAndItemNames()
    {
        var rule = await CreateRuleAsync();
        await CreateItemAsync(title: "Older item");
        await Factory.CreateScheduler().RunOnceAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await CreateItemAsync(title: "Newer item");
        await Factory.CreateScheduler().RunOnceAsync();

        var sends = await Client.GetFromJsonAsync<List<SendResponse>>("/api/sends");

        Assert.NotNull(sends);
        Assert.Equal(["Newer item", "Older item"], sends.Select(s => s.ItemTitle));
        var newest = sends[0];
        Assert.Equal((rule.Id, rule.Name), (newest.RuleId, newest.RuleName));
        Assert.Equal(("Email", "Sent", "owner@example.com"), (newest.Channel, newest.Status, newest.Recipient));
        Assert.Equal("Reminder: Newer item is due soon.", newest.Body);
    }

    [Fact]
    public async Task Sends_HonoursLimit()
    {
        await CreateRuleAsync();
        await CreateItemAsync(title: "One");
        await CreateItemAsync(title: "Two");
        await Factory.CreateScheduler().RunOnceAsync();

        Assert.Single(await Client.GetFromJsonAsync<List<SendResponse>>("/api/sends?limit=1") ?? []);
    }

    [Theory]
    [InlineData("/api/sends?limit=0")]
    [InlineData("/api/sends?limit=501")]
    [InlineData("/api/audit?limit=0")]
    public async Task OutOfRangeLimit_Returns400(string url)
    {
        var response = await Client.GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("limit", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Audit_RecordsRuleDisableAndEnable_OnlyWhenTheStateChanges()
    {
        var rule = await CreateRuleAsync();

        await Client.PostAsync($"/api/rules/{rule.Id}/disable", null);
        await Client.PostAsync($"/api/rules/{rule.Id}/disable", null);
        await Client.PostAsync($"/api/rules/{rule.Id}/enable", null);

        var audit = await Client.GetFromJsonAsync<List<AuditEntryResponse>>("/api/audit");
        Assert.NotNull(audit);
        Assert.Equal(["RuleEnabled", "RuleDisabled"], audit.Select(a => a.Event));
        Assert.All(audit, a => Assert.Equal(rule.Id, a.RuleId));
    }

    [Fact]
    public async Task Audit_ShowsSchedulerDecisions_NewestFirst()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await Factory.CreateScheduler(workerId: "worker-1").RunOnceAsync();

        var audit = await Client.GetFromJsonAsync<List<AuditEntryResponse>>("/api/audit");

        Assert.NotNull(audit);
        Assert.Equal(["RunCompleted", "SendSucceeded", "SendClaimed"], audit.Select(a => a.Event));
        Assert.All(audit, a => Assert.Equal("worker-1", a.WorkerId));
    }
}
