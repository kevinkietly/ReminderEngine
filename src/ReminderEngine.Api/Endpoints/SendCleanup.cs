using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Endpoints;

internal static class SendCleanup
{
    /// <summary>
    /// Saves a soft delete (already applied to the tracked rule or item) and, in the same transaction,
    /// marks that rule's or item's pending retries as failed, so the scheduler doesn't send a reminder
    /// for something the user has just deleted. A send already claimed by a worker finishes.
    /// </summary>
    /// <remarks>
    /// The database connection retries transient errors, and SQL Server's retrying execution strategy
    /// only allows a transaction it controls, hence <c>ExecuteInTransactionAsync</c>.
    /// </remarks>
    public static async Task SaveDeletionAsync(
        ReminderDbContext db, IQueryable<SendEntity> sends, string what, DateTimeOffset now, CancellationToken ct)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteInTransactionAsync(
            async token =>
            {
                await db.SaveChangesAsync(acceptAllChangesOnSuccess: false, token);
                await sends
                    .Where(s => s.Status == SendStatus.WillRetry)
                    .ExecuteUpdateAsync(
                        set => set
                            .SetProperty(s => s.Status, SendStatus.Failed)
                            .SetProperty(s => s.LastError, $"Not retried: the {what} was deleted.")
                            .SetProperty(s => s.UpdatedUtc, now),
                        token);
            },
            verifySucceeded: _ => Task.FromResult(false),
            ct);
        db.ChangeTracker.AcceptAllChanges();
    }
}
