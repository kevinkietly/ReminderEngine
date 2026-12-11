using System.ComponentModel.DataAnnotations;

namespace ReminderEngine.Api.Scheduling;

/// <summary>The <c>Scheduler</c> configuration section.</summary>
public sealed class SchedulerOptions
{
    public const string SectionName = "Scheduler";

    /// <summary>Run the background worker. Tests turn it off and call <see cref="ReminderScheduler.RunOnceAsync"/> directly.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Time between runs (spec 9.2: every minute).</summary>
    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan Interval { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>Evaluate and record what would be sent, but call no notifier.</summary>
    public bool DryRun { get; set; }

    /// <summary>How far back a missed reminder is still sent (spec 9.2: 24 hours). Also bounds retries.</summary>
    [Range(typeof(TimeSpan), "00:01:00", "7.00:00:00")]
    public TimeSpan CatchUpWindow { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Total delivery attempts per reminder, counting the first.</summary>
    [Range(1, 10)]
    public int MaxAttempts { get; set; } = 3;

    /// <summary>
    /// How long a worker owns a claimed send. If its result isn't saved by then, the worker is assumed
    /// to have stopped and a later run sends it again (counting as an attempt). Keep it well above the
    /// notifier timeouts, or a slow but healthy send will be sent twice.
    /// </summary>
    [Range(typeof(TimeSpan), "00:01:00", "1.00:00:00")]
    public TimeSpan ClaimLease { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>Names this worker in the send log and audit log. Defaults to the machine name plus a random suffix.</summary>
    [MaxLength(100)]
    public string WorkerId { get; set; } = $"{Environment.MachineName}-{Guid.NewGuid().ToString("N")[..6]}";
}
