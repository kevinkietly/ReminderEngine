using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Scheduling;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

/// <summary>
/// The core promise: each reminder (rule, item, fire date) is sent at most once, whether the scheduler
/// runs again, restarts, or runs as several workers at the same moment.
/// </summary>
public class IdempotencyTests(SqlServerFixture sqlServer) : SchedulerTestBase(sqlServer)
{
    [Fact]
    public async Task DueReminder_IsSentOnce_WithTheTemplateFilledIn()
    {
        var rule = await CreateRuleAsync();
        var item = await CreateItemAsync();

        var summary = await Factory.CreateScheduler().RunOnceAsync();

        Assert.Equal(1, summary.Sent);
        var message = Assert.Single(Factory.Email.Calls);
        Assert.Equal("owner@example.com", message.To);
        Assert.Equal("Certificate due in 3 days", message.Subject);
        Assert.Equal("Reminder: Renew test certificate is due soon.", message.Body);

        var send = Assert.Single(await SendsAsync());
        Assert.Equal((rule.Id, item.Id, new DateOnly(2026, 3, 2)), (send.RuleId, send.ItemId, send.FireDate));
        Assert.Equal(SendStatus.Sent, send.Status);
        Assert.Equal(1, send.Attempts);
        Assert.Equal(Factory.Clock.GetUtcNow(), send.SentUtc);
        Assert.Equal(
            [AuditEvent.SendClaimed, AuditEvent.SendSucceeded, AuditEvent.RunCompleted],
            await AuditEventsAsync());
    }

    [Fact]
    public async Task RunningAgain_SendsNothingAndWritesNoAudit()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        var scheduler = Factory.CreateScheduler();
        await scheduler.RunOnceAsync();
        var auditCount = (await AuditEventsAsync()).Count;

        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await scheduler.RunOnceAsync();

        Assert.False(second.HasActivity);
        Assert.Single(Factory.Email.Calls);
        Assert.Equal(auditCount, (await AuditEventsAsync()).Count);
    }

    [Fact]
    public async Task Restart_NewWorkerInstance_DoesNotResend()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await Factory.CreateScheduler(workerId: "before-restart").RunOnceAsync();

        // A new process has no memory of the first one; only the database remembers.
        Factory.Clock.Advance(TimeSpan.FromMinutes(5));
        await Factory.CreateScheduler(workerId: "after-restart").RunOnceAsync();

        Assert.Single(Factory.Email.Calls);
        Assert.Single(await SendsAsync());
    }

    [Fact]
    public async Task RunningEveryTenMinutesForTwoDays_SendsExactlyOnce()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        var scheduler = Factory.CreateScheduler();
        Factory.Clock.Advance(TimeSpan.FromHours(-12));

        for (var i = 0; i < 2 * 24 * 6; i++)
        {
            await scheduler.RunOnceAsync();
            Factory.Clock.Advance(TimeSpan.FromMinutes(10));
        }

        Assert.Single(Factory.Email.Calls);
    }

    [Fact]
    public async Task NotDueYet_SendsNothingAndWritesNoAudit()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(-1));

        var summary = await Factory.CreateScheduler().RunOnceAsync();

        Assert.False(summary.HasActivity);
        Assert.Empty(await SendsAsync());
        Assert.Empty(await AuditEventsAsync());
    }

    [Fact]
    public async Task UniqueIndex_RejectsASecondRowForTheSameOccurrence()
    {
        // The database-level guarantee everything else rests on, tested without the scheduler.
        var rule = await CreateRuleAsync();
        var item = await CreateItemAsync();
        SendEntity Row() => new()
        {
            RuleId = rule.Id, ItemId = item.Id, FireDate = new DateOnly(2026, 3, 2), DueAtUtc = Factory.Clock.GetUtcNow(),
            Subject = "s", Body = "b", ClaimedBy = "worker", Status = SendStatus.Claimed,
        };

        await using (var first = Factory.CreateDbContext())
        {
            first.Sends.Add(Row());
            await first.SaveChangesAsync();
        }

        await using var second = Factory.CreateDbContext();
        second.Sends.Add(Row());
        var ex = await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync());
        Assert.True(ReminderScheduler.IsUniqueViolation(ex));
    }

    [Fact]
    public async Task Race_WorkerWithStaleView_LosesTheInsertAndSkips()
    {
        // Worker B reads the send log (nothing there), then pauses just before its INSERT. Worker A runs
        // the whole cycle and sends. B resumes believing the reminder is unsent; the unique index stops it.
        await CreateRuleAsync();
        await CreateItemAsync();
        var workerA = Factory.CreateScheduler(workerId: "worker-a");
        var pause = new PauseBeforeCommand(
            sql => sql.Contains("INSERT INTO [Sends]", StringComparison.Ordinal),
            async () => await workerA.RunOnceAsync());
        var workerB = Factory.CreateScheduler(workerId: "worker-b", interceptors: pause);

        var b = await workerB.RunOnceAsync();

        Assert.True(pause.Fired);
        Assert.Equal(1, b.DuplicatesSkipped);
        Assert.Equal(0, b.Sent);
        Assert.Single(Factory.Email.Calls);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal("worker-a", send.ClaimedBy);
        Assert.Contains(AuditEvent.DuplicateSkipped, await AuditEventsAsync());
    }

    [Fact]
    public async Task FiveConcurrentWorkers_SendEachOfTwentyRemindersExactlyOnce()
    {
        await CreateRuleAsync();
        for (var i = 0; i < 20; i++)
        {
            await CreateItemAsync(title: $"Synthetic item {i:00}");
        }

        for (var round = 0; round < 3; round++)
        {
            var workers = Enumerable.Range(0, 5).Select(w => Factory.CreateScheduler(workerId: $"worker-{w}"));
            await Task.WhenAll(workers.Select(w => Task.Run(() => w.RunOnceAsync())));
            Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(20, Factory.Email.Calls.Count);
        Assert.Equal(20, Factory.Email.Calls.Select(c => c.Body).Distinct().Count());
        var sends = await SendsAsync();
        Assert.Equal(20, sends.Count);
        Assert.All(sends, s => Assert.Equal(SendStatus.Sent, s.Status));
    }

    [Fact]
    public async Task DisabledRule_SendsNothing()
    {
        var rule = await CreateRuleAsync();
        await CreateItemAsync();
        await Client.PostAsync($"/api/rules/{rule.Id}/disable", null);

        await Factory.CreateScheduler().RunOnceAsync();

        Assert.Empty(Factory.Email.Calls);
    }

    [Fact]
    public async Task OwnerWithoutAddress_IsRecordedOnce_AsNoAddress()
    {
        await CreateRuleAsync(new
        {
            name = "Text the owner",
            condition = new { type = "DaysBeforeDate", field = "DueDate", days = 3 },
            action = new { channel = "Sms", template = "{title} is due." },
            timeZoneId = "America/Los_Angeles",
        });
        await CreateItemAsync(phone: null);
        var scheduler = Factory.CreateScheduler();

        await scheduler.RunOnceAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await scheduler.RunOnceAsync();

        Assert.Empty(Factory.Sms.Calls);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal(SendStatus.NoAddress, send.Status);
        Assert.Null(send.Recipient);
        Assert.Single(await AuditEventsAsync(), e => e == AuditEvent.NoAddressRecorded);
    }
}
