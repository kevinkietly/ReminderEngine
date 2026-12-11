using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Core.Evaluation;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Scheduling;

/// <summary>
/// One scheduler run: evaluate the rules, claim each due reminder in the database, then send it.
/// <para>
/// Idempotency rests on one rule: <b>claim before you send</b>. Claiming means inserting the reminder's
/// row into <c>Sends</c>, whose unique index on (RuleId, ItemId, FireDate) lets only one insert ever
/// succeed. Whoever inserts the row owns the send; anyone else gets a duplicate-key error and skips it.
/// That holds across restarts, overlapping runs and several workers, with no locks held while sending.
/// </para>
/// <para>
/// A claim is a lease: it expires after <see cref="SchedulerOptions.ClaimLease"/>. If the worker dies
/// after claiming and before recording the result, a later run finds the expired claim and sends it
/// again. That makes delivery "at least once", bounded by <see cref="SchedulerOptions.MaxAttempts"/>.
/// </para>
/// </summary>
public sealed partial class ReminderScheduler(
    ReminderDbContext db,
    IEnumerable<INotifier> notifiers,
    TimeProvider clock,
    IOptions<SchedulerOptions> options,
    ILogger<ReminderScheduler> logger)
{
    private readonly SchedulerOptions _options = options.Value;
    private readonly Dictionary<Channel, INotifier> _notifiers = notifiers.ToDictionary(n => n.Channel);

    public async Task<RunSummary> RunOnceAsync(CancellationToken cancellationToken = default)
    {
        var now = clock.GetUtcNow();
        var windowStart = now - _options.CatchUpWindow;
        var summary = new RunSummary();

        // Rows change under us (other workers, ExecuteUpdate), so never trust entities tracked by an earlier run.
        db.ChangeTracker.Clear();

        // Retries first, so a send that fails later in this run waits for the next run instead of
        // being retried straight away.
        if (!_options.DryRun)
        {
            await RetryFailedAsync(windowStart, summary, cancellationToken);
            await RecoverExpiredClaimsAsync(windowStart, summary, cancellationToken);
        }

        var rules = (await db.Rules.AsNoTracking().Where(r => r.IsEnabled).ToListAsync(cancellationToken))
            .ConvertAll(r => r.ToCore());
        if (rules.Count > 0)
        {
            var items = (await db.Items.AsNoTracking().ToListAsync(cancellationToken)).ConvertAll(i => i.ToCore());
            var alreadyRecorded = await LoadRecordedKeysAsync(windowStart, cancellationToken);
            var result = new RuleEvaluator(new EvaluatorOptions { CatchUpWindow = _options.CatchUpWindow })
                .EvaluateDetailed(rules, items, now, alreadyRecorded);

            var rulesById = rules.ToDictionary(r => r.Id);
            var itemsById = items.ToDictionary(i => i.Id);

            foreach (var occurrence in result.NoAddress)
            {
                await RecordNoAddressAsync(occurrence, rulesById[occurrence.Key.RuleId], itemsById[occurrence.Key.ItemId], summary, cancellationToken);
            }

            foreach (var occurrence in result.Due)
            {
                await ClaimAndSendAsync(occurrence, rulesById[occurrence.Key.RuleId], itemsById[occurrence.Key.ItemId], summary, cancellationToken);
            }
        }

        if (summary.HasActivity)
        {
            await AppendAuditAsync(AuditEvent.RunCompleted, summary.ToString() + (_options.DryRun ? " (dry run)" : ""), cancellationToken: CancellationToken.None);
            LogRunCompleted(logger, _options.WorkerId, summary);
        }

        return summary;
    }

    /// <summary>
    /// Keys already in the send log near the window. This is only a shortcut that saves a failed insert
    /// per reminder per run; correctness comes from the unique index, which also covers a row another
    /// worker inserts after this query. Fire dates are local dates, so look back two extra days.
    /// </summary>
    private async Task<HashSet<OccurrenceKey>> LoadRecordedKeysAsync(DateTimeOffset windowStart, CancellationToken ct)
    {
        var fromDate = DateOnly.FromDateTime(windowStart.UtcDateTime).AddDays(-2);
        var keys = await db.Sends.AsNoTracking()
            .Where(s => s.FireDate >= fromDate)
            .Select(s => new { s.RuleId, s.ItemId, s.FireDate })
            .ToListAsync(ct);
        return keys.Select(k => new OccurrenceKey(k.RuleId, k.ItemId, k.FireDate)).ToHashSet();
    }

    private async Task ClaimAndSendAsync(Occurrence occurrence, Rule rule, Item item, RunSummary summary, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var send = new SendEntity
        {
            RuleId = occurrence.Key.RuleId,
            ItemId = occurrence.Key.ItemId,
            FireDate = occurrence.Key.FireDate,
            DueAtUtc = occurrence.DueAtUtc,
            Channel = occurrence.Channel,
            Recipient = occurrence.Recipient,
            Subject = Truncate(rule.Name, ReminderDbContext.NameMaxLength),
            Body = Truncate(MessageTemplate.Render(occurrence.Template, item, occurrence.Key.FireDate), ReminderDbContext.BodyMaxLength),
            Status = _options.DryRun ? SendStatus.DryRun : SendStatus.Claimed,
            Attempts = _options.DryRun ? 0 : 1,
            ClaimedBy = _options.WorkerId,
            LeaseExpiresUtc = _options.DryRun ? null : now + _options.ClaimLease,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        var auditEvent = _options.DryRun ? AuditEvent.DryRunRecorded : AuditEvent.SendClaimed;
        var details = _options.DryRun
            ? $"Dry run: would send {send.Channel} to {send.Recipient}. Nothing was sent."
            : $"Claimed {send.Channel} to {send.Recipient}.";

        if (!await TryClaimAsync(send, auditEvent, details, ct))
        {
            summary.DuplicatesSkipped++;
            await AppendAuditAsync(AuditEvent.DuplicateSkipped, "Already claimed by another run or worker; skipped.", send.RuleId, send.ItemId, cancellationToken: ct);
            return;
        }

        if (_options.DryRun)
        {
            summary.DryRun++;
            return;
        }

        await DeliverAsync(send, summary, ct);
    }

    private async Task RecordNoAddressAsync(UnsendableOccurrence occurrence, Rule rule, Item item, RunSummary summary, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var send = new SendEntity
        {
            RuleId = occurrence.Key.RuleId,
            ItemId = occurrence.Key.ItemId,
            FireDate = occurrence.Key.FireDate,
            DueAtUtc = occurrence.DueAtUtc,
            Channel = occurrence.Channel,
            Recipient = null,
            Subject = Truncate(rule.Name, ReminderDbContext.NameMaxLength),
            Body = Truncate(MessageTemplate.Render(rule.Action.Template, item, occurrence.Key.FireDate), ReminderDbContext.BodyMaxLength),
            Status = SendStatus.NoAddress,
            ClaimedBy = _options.WorkerId,
            CreatedUtc = now,
            UpdatedUtc = now,
        };

        // Recording it claims the key too, so the gap is logged once rather than on every run.
        if (await TryClaimAsync(send, AuditEvent.NoAddressRecorded, $"Owner '{item.Owner.Name}' has no {occurrence.Channel} address.", ct))
        {
            summary.NoAddress++;
        }
    }

    /// <summary>
    /// Inserts the send row and its audit entry in one transaction. Returns false if the unique index
    /// says this occurrence already has a row: someone else owns it.
    /// </summary>
    private async Task<bool> TryClaimAsync(SendEntity send, AuditEvent auditEvent, string details, CancellationToken ct)
    {
        db.Sends.Add(send);
        var audit = NewAudit(auditEvent, details, send.RuleId, send.ItemId, send.Id);
        db.AuditEntries.Add(audit);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            db.Entry(send).State = EntityState.Detached;
            db.Entry(audit).State = EntityState.Detached;
            return false;
        }
    }

    /// <summary>
    /// Retries sends that failed transiently. Each retry is claimed with a conditional UPDATE
    /// (compare-and-swap on Status and Attempts), so if two workers see the same row only one gets
    /// "1 row affected" and sends it.
    /// </summary>
    private async Task RetryFailedAsync(DateTimeOffset windowStart, RunSummary summary, CancellationToken ct)
    {
        var max = _options.MaxAttempts;
        var candidates = await db.Sends.AsNoTracking()
            .Where(s => s.Status == SendStatus.WillRetry && s.DueAtUtc > windowStart && s.Attempts < max)
            .OrderBy(s => s.DueAtUtc)
            .Select(s => new { s.Id, s.Attempts })
            .ToListAsync(ct);

        foreach (var candidate in candidates)
        {
            var now = clock.GetUtcNow();
            var workerId = _options.WorkerId;
            var claimed = await db.Sends
                .Where(s => s.Id == candidate.Id && s.Status == SendStatus.WillRetry && s.Attempts == candidate.Attempts)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(s => s.Status, SendStatus.Claimed)
                        .SetProperty(s => s.Attempts, s => s.Attempts + 1)
                        .SetProperty(s => s.ClaimedBy, workerId)
                        .SetProperty(s => s.UpdatedUtc, now)
                        .SetProperty(s => s.LeaseExpiresUtc, now + _options.ClaimLease),
                    ct);

            if (claimed == 0)
            {
                summary.DuplicatesSkipped++;
                await AppendAuditAsync(AuditEvent.DuplicateSkipped, "Retry already claimed by another worker; skipped.", sendId: candidate.Id, cancellationToken: ct);
                continue;
            }

            var send = await db.Sends.SingleAsync(s => s.Id == candidate.Id, ct);
            summary.Retried++;
            await AppendAuditAsync(AuditEvent.RetryClaimed, $"Attempt {send.Attempts} of {max}.", send.RuleId, send.ItemId, send.Id, ct);
            await DeliverAsync(send, summary, ct);
        }
    }

    /// <summary>
    /// Finds sends stuck in <see cref="SendStatus.Claimed"/> whose lease has run out (the worker that
    /// claimed them stopped before saving a result) and sends them again.
    /// </summary>
    private async Task RecoverExpiredClaimsAsync(DateTimeOffset windowStart, RunSummary summary, CancellationToken ct)
    {
        var expiredBefore = clock.GetUtcNow();
        var max = _options.MaxAttempts;
        var candidates = await db.Sends.AsNoTracking()
            .Where(s => s.Status == SendStatus.Claimed && s.LeaseExpiresUtc < expiredBefore)
            .OrderBy(s => s.DueAtUtc)
            .Select(s => new { s.Id, s.Attempts, s.DueAtUtc, RuleExists = db.Rules.Any(r => r.Id == s.RuleId), ItemExists = db.Items.Any(i => i.Id == s.ItemId) })
            .ToListAsync(ct);

        foreach (var candidate in candidates)
        {
            var now = clock.GetUtcNow();
            var workerId = _options.WorkerId;
            string? reason = candidate switch
            {
                { RuleExists: false } => "the rule was deleted",
                { ItemExists: false } => "the item was deleted",
                _ when candidate.Attempts >= max => $"all {max} attempts used",
                _ when candidate.DueAtUtc <= windowStart => "too late to send",
                _ => null,
            };

            if (reason is not null)
            {
                var abandoned = await db.Sends
                    .Where(s => s.Id == candidate.Id && s.Status == SendStatus.Claimed && s.Attempts == candidate.Attempts)
                    .ExecuteUpdateAsync(
                        set => set
                            .SetProperty(s => s.Status, SendStatus.Failed)
                            .SetProperty(s => s.LastError, $"Outcome unknown: {reason}.")
                            .SetProperty(s => s.UpdatedUtc, now),
                        ct);

                if (abandoned == 1)
                {
                    summary.Abandoned++;
                    await AppendAuditAsync(AuditEvent.ClaimAbandoned, $"Abandoned because {reason}.", sendId: candidate.Id, cancellationToken: ct);
                }
                continue;
            }
            var reclaimed = await db.Sends
                .Where(s => s.Id == candidate.Id && s.Status == SendStatus.Claimed && s.Attempts == candidate.Attempts)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(s => s.Attempts, s => s.Attempts + 1)
                        .SetProperty(s => s.ClaimedBy, workerId)
                        .SetProperty(s => s.UpdatedUtc, now)
                        .SetProperty(s => s.LeaseExpiresUtc, now + _options.ClaimLease),
                    ct);

            if (reclaimed == 0)
            {
                summary.DuplicatesSkipped++;
                await AppendAuditAsync(AuditEvent.DuplicateSkipped, "Recovery already claimed by another worker; skipped.", sendId: candidate.Id, cancellationToken: ct);
                continue;
            }

            var send = await db.Sends.SingleAsync(s => s.Id == candidate.Id, ct);
            summary.Recovered++;
            await AppendAuditAsync(AuditEvent.ClaimRecovered, $"Attempt {send.Attempts} of {max}.", send.RuleId, send.ItemId, send.Id, ct);
            await DeliverAsync(send, summary, ct);
        }
    }

    private async Task DeliverAsync(SendEntity send, RunSummary summary, CancellationToken ct)
    {
        SendResult result;
        if (!_notifiers.TryGetValue(send.Channel, out var notifier))
        {
            result = SendResult.PermanentFailure($"No notifier is registered for {send.Channel}.");
        }
        else
        {
            try
            {
                result = await notifier.SendAsync(new Notification(send.Channel, send.Recipient!, send.Subject, send.Body), ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                result = SendResult.TransientFailure($"{ex.GetType().Name}: {ex.Message}");
            }
        }

        var now = clock.GetUtcNow();
        send.UpdatedUtc = now;
        AuditEvent auditEvent;
        string details;
        if (result.Succeeded)
        {
            send.Status = SendStatus.Sent;
            send.SentUtc = now;
            send.ProviderMessageId = result.ProviderMessageId;
            send.LastError = null;
            auditEvent = AuditEvent.SendSucceeded;
            details = $"Sent {send.Channel} to {send.Recipient} on attempt {send.Attempts}.";
        }
        else if (result.IsTransient && send.Attempts < _options.MaxAttempts)
        {
            send.Status = SendStatus.WillRetry;
            send.LastError = Truncate(result.Error ?? "Unknown error", ReminderDbContext.ErrorMaxLength);
            auditEvent = AuditEvent.SendWillRetry;
            details = $"Attempt {send.Attempts} of {_options.MaxAttempts} failed; will retry. {send.LastError}";
        }
        else
        {
            send.Status = SendStatus.Failed;
            send.LastError = Truncate(result.Error ?? "Unknown error", ReminderDbContext.ErrorMaxLength);
            auditEvent = AuditEvent.SendFailed;
            details = $"Failed on attempt {send.Attempts}. {send.LastError}";
        }

        // TODO(Kevin, step 3): fence this write. If this worker's lease ran out and another worker has
        // reclaimed the row (its Attempts moved on), this result is stale: don't overwrite the row; audit
        // StaleResultIgnored and count RunSummary.StaleResults instead.
        var saved = await db.Sends.
            Where(s => s.Id == send.Id && s.Status == SendStatus.Claimed && s.Attempts == send.Attempts).
            ExecuteUpdateAsync(
                set => set
                    .SetProperty(s => s.Status, SendStatus.Sent)
                    .SetProperty(s => s.SentUtc, now)
                    .SetProperty(s => s.ProviderMessageId, result.ProviderMessageId)
                    .SetProperty(s => s.LastError, send.LastError)
                    .SetProperty(s => s.UpdatedUtc, now),
                ct);

        db.ChangeTracker.Clear();               

        if (saved == 0)
        {
            // Don't increment summary.Sent/Succeeded/Failed, because the result is stale and therefore ignored.
            summary.StaleResults++;
            await AppendAuditAsync(AuditEvent.StaleResultIgnored, "Another worker reclaimed the send; this result is stale and was ignored.", send.RuleId, send.ItemId, send.Id, ct);
            return;
        }
        else
        {
            switch (send.Status)
            {
                case SendStatus.Sent:
                    summary.Sent++;
                    break;
                case SendStatus.WillRetry:
                    summary.WillRetry++;
                    break;
                case SendStatus.Failed:
                    summary.Failed++;
                    break;
            }
            db.AuditEntries.Add(NewAudit(auditEvent, details, send.RuleId, send.ItemId, send.Id)); 
        }
    }

    private async Task AppendAuditAsync(
        AuditEvent auditEvent, string details, Guid? ruleId = null, Guid? itemId = null, Guid? sendId = null, CancellationToken cancellationToken = default)
    {
        db.AuditEntries.Add(NewAudit(auditEvent, details, ruleId, itemId, sendId));
        await db.SaveChangesAsync(cancellationToken);
    }

    private AuditEntryEntity NewAudit(AuditEvent auditEvent, string details, Guid? ruleId, Guid? itemId, Guid? sendId) => new()
    {
        AtUtc = clock.GetUtcNow(),
        Event = auditEvent,
        RuleId = ruleId,
        ItemId = itemId,
        SendId = sendId,
        WorkerId = _options.WorkerId,
        Details = Truncate(details, ReminderDbContext.DetailsMaxLength),
    };

    /// <summary>SQL Server error 2601 (unique index) or 2627 (unique constraint).</summary>
    public static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException { Number: 2601 or 2627 };

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];

    [LoggerMessage(Level = LogLevel.Information, Message = "Scheduler run by {WorkerId}: {Summary}")]
    private static partial void LogRunCompleted(ILogger logger, string workerId, RunSummary summary);
}

/// <summary>Counts from one run.</summary>
public sealed class RunSummary
{
    public int Sent { get; set; }

    public int Failed { get; set; }

    public int WillRetry { get; set; }

    public int Retried { get; set; }

    public int DryRun { get; set; }

    public int NoAddress { get; set; }

    public int DuplicatesSkipped { get; set; }

    /// <summary>Expired claims this run reclaimed to send again.</summary>
    public int Recovered { get; set; }

    /// <summary>Expired claims this run gave up on.</summary>
    public int Abandoned { get; set; }

    /// <summary>Results this run didn't save because another worker had reclaimed the send.</summary>
    public int StaleResults { get; set; }

    public bool HasActivity =>
        Sent + Failed + WillRetry + Retried + DryRun + NoAddress + DuplicatesSkipped + Recovered + Abandoned + StaleResults > 0;

    public override string ToString() =>
        $"sent {Sent}, failed {Failed}, will retry {WillRetry}, retried {Retried}, recovered {Recovered}, abandoned {Abandoned}, " +
        $"stale results {StaleResults}, dry run {DryRun}, no address {NoAddress}, duplicates skipped {DuplicatesSkipped}";
}
