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

    /// <summary>Names this worker in the send log and audit log. Defaults to the machine name plus a random suffix.</summary>
    [MaxLength(100)]
    public string WorkerId { get; set; } = $"{Environment.MachineName}-{Guid.NewGuid().ToString("N")[..6]}";
}
