using Microsoft.Extensions.Options;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Scheduling;

/// <summary>
/// The background worker: runs <see cref="ReminderScheduler"/> once at startup and then on every tick
/// of a <see cref="PeriodicTimer"/>. Each run gets its own DI scope (and so its own DbContext). A failed
/// run is logged and audited, and the next tick tries again.
/// </summary>
public sealed partial class SchedulerService(
    IServiceScopeFactory scopes,
    IOptions<SchedulerOptions> options,
    TimeProvider clock,
    ILogger<SchedulerService> logger) : BackgroundService
{
    private readonly SchedulerOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.Enabled)
        {
            LogDisabled(logger);
            return;
        }

        LogStarting(logger, _options.WorkerId, _options.Interval, _options.DryRun);
        using var timer = new PeriodicTimer(_options.Interval, clock);
        try
        {
            do
            {
                await RunSafelyAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal shutdown.
        }
    }

    private async Task RunSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ReminderScheduler>().RunOnceAsync(stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !stoppingToken.IsCancellationRequested)
        {
            LogRunFailed(logger, ex);
            await TryAuditFailureAsync(ex);
        }
    }

    private async Task TryAuditFailureAsync(Exception error)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<ReminderDbContext>();
            var details = $"{error.GetType().Name}: {error.Message}";
            db.AuditEntries.Add(new AuditEntryEntity
            {
                AtUtc = clock.GetUtcNow(),
                Event = AuditEvent.RunFailed,
                WorkerId = _options.WorkerId,
                Details = details.Length <= ReminderDbContext.DetailsMaxLength ? details : details[..ReminderDbContext.DetailsMaxLength],
            });
            await db.SaveChangesAsync();
        }
#pragma warning disable CA1031 // The database may be what failed; the log already has the error.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogAuditFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduler is disabled (Scheduler:Enabled = false).")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduler {WorkerId} starting: every {Interval}, dry run {DryRun}.")]
    private static partial void LogStarting(ILogger logger, string workerId, TimeSpan interval, bool dryRun);

    [LoggerMessage(Level = LogLevel.Error, Message = "Scheduler run failed; the next tick will try again.")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not write the RunFailed audit entry.")]
    private static partial void LogAuditFailed(ILogger logger, Exception exception);
}
