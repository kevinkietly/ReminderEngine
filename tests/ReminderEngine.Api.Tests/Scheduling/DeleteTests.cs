using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

/// <summary>DELETE /api/rules/{id} and /api/items/{id}: soft delete, and what it means for sending.</summary>
public class DeleteTests(SqlServerFixture sqlServer) : SchedulerTestBase(sqlServer)
{
    private static readonly Func<Notification, SendResult> Timeout = _ => SendResult.TransientFailure("Timed out.");

    [Fact]
    public async Task DeleteRule_Returns204_HidesIt_AndKeepsTheRow()
    {
        var rule = await CreateRuleAsync();

        var response = await Client.DeleteAsync($"/api/rules/{rule.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await Client.GetFromJsonAsync<List<RuleResponse>>("/api/rules") ?? []);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/rules/{rule.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.PostAsync($"/api/rules/{rule.Id}/enable", null)).StatusCode);

        await using var db = Factory.CreateDbContext();
        var row = await db.Rules.IgnoreQueryFilters().SingleAsync();
        Assert.Equal(Factory.Clock.GetUtcNow(), row.DeletedUtc);
        Assert.Contains(AuditEvent.RuleDeleted, await AuditEventsAsync());
    }

    [Fact]
    public async Task DeleteItem_Returns204_HidesIt_AndKeepsTheRowAndDates()
    {
        var item = await CreateItemAsync();

        var response = await Client.DeleteAsync($"/api/items/{item.Id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await Client.GetFromJsonAsync<List<ItemResponse>>("/api/items") ?? []);
        Assert.Equal(HttpStatusCode.NotFound, (await Client.GetAsync($"/api/items/{item.Id}")).StatusCode);

        await using var db = Factory.CreateDbContext();
        var row = await db.Items.IgnoreQueryFilters().SingleAsync();
        Assert.NotNull(row.DeletedUtc);
        Assert.Single(row.Dates);
        Assert.Contains(AuditEvent.ItemDeleted, await AuditEventsAsync());
    }

    [Theory]
    [InlineData("/api/rules")]
    [InlineData("/api/items")]
    public async Task Delete_UnknownId_Returns404(string path)
    {
        Assert.Equal(HttpStatusCode.NotFound, (await Client.DeleteAsync($"{path}/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task Delete_Twice_IsHarmless_AndAuditsOnce()
    {
        var rule = await CreateRuleAsync();

        await Client.DeleteAsync($"/api/rules/{rule.Id}");
        var second = await Client.DeleteAsync($"/api/rules/{rule.Id}");

        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Single(await AuditEventsAsync(), AuditEvent.RuleDeleted);
    }

    [Fact]
    public async Task DeletedRule_DoesNotFire()
    {
        var rule = await CreateRuleAsync();
        await CreateItemAsync();
        await Client.DeleteAsync($"/api/rules/{rule.Id}");

        await Factory.CreateScheduler().RunOnceAsync();

        Assert.Empty(await SendsAsync());
        Assert.Empty(Factory.Email.Calls);
    }

    [Fact]
    public async Task DeletedItem_DoesNotGetReminders()
    {
        await CreateRuleAsync();
        var deleted = await CreateItemAsync(title: "Deleted item");
        await CreateItemAsync(title: "Kept item");
        await Client.DeleteAsync($"/api/items/{deleted.Id}");

        await Factory.CreateScheduler().RunOnceAsync();

        Assert.Equal("Reminder: Kept item is due soon.", Assert.Single(Factory.Email.Calls).Body);
    }

    [Fact]
    public async Task SendLog_StillShowsSendsForDeletedRulesAndItems()
    {
        var rule = await CreateRuleAsync();
        var item = await CreateItemAsync();
        await Factory.CreateScheduler().RunOnceAsync();

        await Client.DeleteAsync($"/api/rules/{rule.Id}");
        await Client.DeleteAsync($"/api/items/{item.Id}");

        var send = Assert.Single(await Client.GetFromJsonAsync<List<SendResponse>>("/api/sends") ?? []);
        Assert.Equal((rule.Name, item.Title, "Sent"), (send.RuleName, send.ItemTitle, send.Status));
    }

    [Fact]
    public async Task DeletingARule_StopsItsPendingRetries()
    {
        var rule = await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        await Factory.CreateScheduler().RunOnceAsync();
        Assert.Equal(SendStatus.WillRetry, Assert.Single(await SendsAsync()).Status);

        await Client.DeleteAsync($"/api/rules/{rule.Id}");
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await Factory.CreateScheduler().RunOnceAsync();

        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Failed, 1, "Not retried: the rule was deleted."), (send.Status, send.Attempts, send.LastError));
        Assert.Single(Factory.Email.Calls);
    }

    [Fact]
    public async Task DeletingAnItem_StopsItsPendingRetries()
    {
        await CreateRuleAsync();
        var item = await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        await Factory.CreateScheduler().RunOnceAsync();

        await Client.DeleteAsync($"/api/items/{item.Id}");

        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Failed, "Not retried: the item was deleted."), (send.Status, send.LastError));
    }
}
