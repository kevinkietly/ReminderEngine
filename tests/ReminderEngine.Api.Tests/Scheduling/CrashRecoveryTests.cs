using ReminderEngine.Api.Data;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Api.Scheduling;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

/// <summary>
/// A worker that stops between claiming a send and saving its result leaves the row in Claimed.
/// The claim is a lease: once it runs out, a later run sends the reminder again (at least once).
/// </summary>
public class CrashRecoveryTests(SqlServerFixture sqlServer) : SchedulerTestBase(sqlServer)
{
    private static readonly TimeSpan Lease = ApiFactory.ClaimLease;

    /// <summary>
    /// Runs one worker that stops while the notifier call is in flight, the way a shutdown or a killed
    /// process would: the claim is saved, the result never is. The notifier records the call, because the
    /// provider may well have accepted the message before the worker went away.
    /// </summary>
    private async Task CrashDuringSendAsync(string workerId = "worker-a", int maxAttempts = 3)
    {
        using var shutdown = new CancellationTokenSource();
        Factory.Email.ThenReturn(_ =>
        {
            shutdown.Cancel();
            throw new OperationCanceledException(shutdown.Token);
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Factory.CreateScheduler(workerId: workerId, maxAttempts: maxAttempts).RunOnceAsync(shutdown.Token));
    }

    // ---- Step 1: every claim gets a lease ----

    [Fact]
    public async Task NewClaim_HasALeaseThatEndsClaimLeaseFromNow()
    {
        await CreateRuleAsync();
        await CreateItemAsync();

        await CrashDuringSendAsync();

        var send = Assert.Single(await SendsAsync());
        Assert.Equal(SendStatus.Claimed, send.Status);
        Assert.Equal(Factory.Clock.GetUtcNow() + Lease, send.LeaseExpiresUtc);
    }

    [Fact]
    public async Task RetryClaim_GetsAFreshLease()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        Factory.Email.ThenReturn(_ => SendResult.TransientFailure("Timed out."));
        await Factory.CreateScheduler().RunOnceAsync();

        Factory.Clock.Advance(TimeSpan.FromMinutes(10));
        await CrashDuringSendAsync();

        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Claimed, 2), (send.Status, send.Attempts));
        Assert.Equal(Factory.Clock.GetUtcNow() + Lease, send.LeaseExpiresUtc);
    }

    [Fact]
    public async Task DryRun_DoesNotSetALease()
    {
        await CreateRuleAsync();
        await CreateItemAsync();

        await Factory.CreateScheduler(dryRun: true).RunOnceAsync();

        Assert.Null(Assert.Single(await SendsAsync()).LeaseExpiresUtc);
    }

    // ---- Step 2: recover expired claims ----

    [Fact]
    public async Task ClaimStillInsideItsLease_IsLeftAlone()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();

        Factory.Clock.Advance(Lease - TimeSpan.FromMinutes(1));
        var summary = await Factory.CreateScheduler(workerId: "worker-b").RunOnceAsync();

        Assert.Equal(0, summary.Recovered);
        Assert.Single(Factory.Email.Calls);
        Assert.Equal(SendStatus.Claimed, Assert.Single(await SendsAsync()).Status);
    }

    [Fact]
    public async Task ExpiredClaim_IsSentAgainByTheNextRun()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();

        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
        var summary = await Factory.CreateScheduler(workerId: "worker-b").RunOnceAsync();

        Assert.Equal((1, 1), (summary.Recovered, summary.Sent));
        Assert.Equal(2, Factory.Email.Calls.Count);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Sent, 2, "worker-b"), (send.Status, send.Attempts, send.ClaimedBy));
        Assert.Contains(AuditEvent.ClaimRecovered, await AuditEventsAsync());
    }

    [Fact]
    public async Task TwoWorkersRecoveringTheSameClaim_SendItOnce()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();
        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));

        // Worker B finds the expired claim, then pauses just before its reclaiming UPDATE while worker C
        // reclaims and sends it. B then tries to reclaim with what it read before C ran.
        var workerC = Factory.CreateScheduler(workerId: "worker-c");
        RunSummary? c = null;
        var pause = new PauseBeforeCommand(
            sql => sql.Contains("UPDATE", StringComparison.Ordinal) && sql.Contains("[Sends]", StringComparison.Ordinal),
            async () => c = await workerC.RunOnceAsync());
        var b = await Factory.CreateScheduler(workerId: "worker-b", interceptors: pause).RunOnceAsync();

        Assert.True(pause.Fired);
        Assert.Equal(1, c!.Recovered);
        Assert.Equal(0, b.Recovered);
        Assert.Equal(2, Factory.Email.Calls.Count);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Sent, 2, "worker-c"), (send.Status, send.Attempts, send.ClaimedBy));
    }

    [Fact]
    public async Task ExpiredClaim_WithAttemptsUsedUp_IsAbandonedNotResent()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync(maxAttempts: 2);
        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
        await CrashDuringSendAsync(workerId: "worker-b", maxAttempts: 2); // the recovery attempt crashes too

        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
        var summary = await Factory.CreateScheduler(workerId: "worker-c", maxAttempts: 2).RunOnceAsync();

        Assert.Equal((0, 1), (summary.Recovered, summary.Abandoned));
        Assert.Equal(2, Factory.Email.Calls.Count);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Failed, 2), (send.Status, send.Attempts));
        Assert.Contains("unknown", send.LastError, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(AuditEvent.ClaimAbandoned, await AuditEventsAsync());
    }

    [Fact]
    public async Task ExpiredClaim_PastTheCatchUpWindow_IsAbandonedNotResent()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();

        Factory.Clock.Advance(TimeSpan.FromHours(25));
        var summary = await Factory.CreateScheduler(workerId: "worker-b").RunOnceAsync();

        Assert.Equal((0, 1), (summary.Recovered, summary.Abandoned));
        Assert.Single(Factory.Email.Calls);
        Assert.Equal(SendStatus.Failed, Assert.Single(await SendsAsync()).Status);
    }

    [Fact]
    public async Task ExpiredClaim_ForADeletedRule_IsAbandonedNotResent()
    {
        var rule = await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();
        (await Client.DeleteAsync($"/api/rules/{rule.Id}")).EnsureSuccessStatusCode();

        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
        var summary = await Factory.CreateScheduler(workerId: "worker-b").RunOnceAsync();

        Assert.Equal((0, 1), (summary.Recovered, summary.Abandoned));
        Assert.Single(Factory.Email.Calls);
        Assert.Equal(SendStatus.Failed, Assert.Single(await SendsAsync()).Status);
    }

    [Fact]
    public async Task DryRun_DoesNotRecoverExpiredClaims()
    {
        await CreateRuleAsync();
        await CreateItemAsync();
        await CrashDuringSendAsync();

        Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
        await Factory.CreateScheduler(dryRun: true).RunOnceAsync();

        Assert.Single(Factory.Email.Calls);
        Assert.Equal(SendStatus.Claimed, Assert.Single(await SendsAsync()).Status);
    }

    // ---- Step 3: fence the result write ----

    [Fact]
    public async Task SlowWorker_FinishingAfterItsLeaseRanOut_DoesNotOverwriteTheRecoveredSend()
    {
        await CreateRuleAsync();
        await CreateItemAsync();

        // Worker A is slow, not dead: while its provider call hangs, its lease runs out and worker B
        // recovers the send and delivers it. Then A's call finally returns.
        RunSummary? b = null;
        Factory.Email.ThenAwait(async _ =>
        {
            Factory.Clock.Advance(Lease + TimeSpan.FromMinutes(1));
            b = await Factory.CreateScheduler(workerId: "worker-b").RunOnceAsync();
            return SendResult.Success("from-slow-worker-a");
        });
        var a = await Factory.CreateScheduler(workerId: "worker-a").RunOnceAsync();

        Assert.Equal(1, b!.Recovered);
        Assert.Equal(1, a.StaleResults);
        var send = Assert.Single(await SendsAsync());
        Assert.Equal((SendStatus.Sent, 2, "worker-b"), (send.Status, send.Attempts, send.ClaimedBy));
        Assert.NotEqual("from-slow-worker-a", send.ProviderMessageId);
        Assert.Contains(AuditEvent.StaleResultIgnored, await AuditEventsAsync());
    }
}
