using ReminderEngine.Api.Data;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

public class DryRunAndRetryTests(SqlServerFixture sqlServer) : SchedulerTestBase(sqlServer)
{
    private static readonly Func<Notification, SendResult> Timeout = _ => SendResult.TransientFailure("Timed out.");

    // ---- Dry run ----

    [Fact]
    public async Task DryRun_RecordsWhatWouldBeSent_AndSendsNothing()
    {
        await CreateRuleAsync();
        await CreateItemAsync();

        var summary = await Factory.CreateScheduler(dryRun: true).RunOnceAsync();

        Assert.Equal(1, summary.DryRun);
        Assert.Empty(Factory.Email.Calls);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal(SendStatus.DryRun, send.Status);
        Assert.Equal("Reminder: Renew test certificate is due soon.", send.Body);
        Assert.Equal(0, send.Attempts);
        Assert.Equal([AuditEvent.DryRunRecorded, AuditEvent.RunCompleted], await AuditEventsAsync());
    }

    [Fact]
    public async Task SwitchingDryRunOff_DoesNotSendRemindersAlreadyDryRun()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await Factory.CreateScheduler(dryRun: true).RunOnceAsync();

        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await Factory.CreateScheduler(dryRun: false).RunOnceAsync();

        Assert.Empty(Factory.Email.Calls);
    }

    [Fact]
    public async Task DryRun_DoesNotRetryFailedSends()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        await Factory.CreateScheduler().RunOnceAsync();

        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await Factory.CreateScheduler(dryRun: true).RunOnceAsync();

        Assert.Single(Factory.Email.Calls);
        Assert.Equal(SendStatus.WillRetry, Assert.Single(await SendsAsync()).Status);
    }

    // ---- Failures and retries ----

    [Fact]
    public async Task TransientFailure_IsRetriedOnTheNextRun()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        var scheduler = Factory.CreateScheduler();

        var first = await scheduler.RunOnceAsync();
        var afterFirst = Assert.Single(await SendsAsync());
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        var second = await scheduler.RunOnceAsync();

        Assert.Equal(1, first.WillRetry);
        Assert.Equal((SendStatus.WillRetry, 1, "Timed out."), (afterFirst.Status, afterFirst.Attempts, afterFirst.LastError));
        Assert.Equal((1, 1), (second.Retried, second.Sent));
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Sent, 2), (send.Status, send.Attempts));
        Assert.Null(send.LastError);
        Assert.Equal(2, Factory.Email.Calls.Count);
        Assert.Contains(AuditEvent.RetryClaimed, await AuditEventsAsync());
    }

    [Fact]
    public async Task TransientFailures_StopAtMaxAttempts()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout, Timeout, Timeout, Timeout);
        var scheduler = Factory.CreateScheduler(maxAttempts: 3);

        for (var run = 0; run < 5; run++)
        {
            await scheduler.RunOnceAsync();
            Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(3, Factory.Email.Calls.Count);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Failed, 3), (send.Status, send.Attempts));
    }

    [Fact]
    public async Task PermanentFailure_IsNotRetried()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(_ => SendResult.PermanentFailure("Mailbox does not exist."));
        var scheduler = Factory.CreateScheduler();

        await scheduler.RunOnceAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await scheduler.RunOnceAsync();

        Assert.Single(Factory.Email.Calls);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Failed, "Mailbox does not exist."), (send.Status, send.LastError));
    }

    [Fact]
    public async Task NotifierThatThrows_IsTreatedAsTransient()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(_ => throw new InvalidOperationException("Provider SDK blew up."));

        await Factory.CreateScheduler().RunOnceAsync();

        var send = Assert.Single(await SendsAsync());
        Assert.Equal(SendStatus.WillRetry, send.Status);
        Assert.Contains("Provider SDK blew up.", send.LastError, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RetryRace_OnlyOneWorkerWinsTheConditionalUpdate()
    {
        // Both workers see the same WillRetry row. B pauses right before its UPDATE; A claims and sends.
        // B's UPDATE ... WHERE Status = 'WillRetry' AND Attempts = 1 then matches no row, so B skips.
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        await Factory.CreateScheduler().RunOnceAsync();
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));

        var workerA = Factory.CreateScheduler(workerId: "worker-a");
        var pause = new PauseBeforeCommand(
            sql => sql.StartsWith("UPDATE [s]", StringComparison.Ordinal) || sql.Contains("\nUPDATE [s]", StringComparison.Ordinal),
            async () => await workerA.RunOnceAsync());
        var b = await Factory.CreateScheduler(workerId: "worker-b", interceptors: pause).RunOnceAsync();

        Assert.True(pause.Fired);
        Assert.Equal((0, 1), (b.Retried, b.DuplicatesSkipped));
        Assert.Equal(2, Factory.Email.Calls.Count);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Sent, 2, "worker-a"), (send.Status, send.Attempts, send.ClaimedBy));
    }

    [Fact]
    public async Task FailedRetries_OlderThanTheCatchUpWindow_AreLeftAlone()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(Timeout);
        await Factory.CreateScheduler().RunOnceAsync();

        Factory.Clock.Advance(TimeSpan.FromHours(25));
        await Factory.CreateScheduler().RunOnceAsync();

        Assert.Single(Factory.Email.Calls);
    }
}
