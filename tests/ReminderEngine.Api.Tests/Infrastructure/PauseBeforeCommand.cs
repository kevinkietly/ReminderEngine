using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>
/// Runs <paramref name="beforeCommand"/> once, just before the first SQL command whose text matches
/// <paramref name="matches"/>. Tests use it to make a race happen on purpose: worker B pauses right
/// before its INSERT (or UPDATE), worker A runs to completion, then B continues with stale information.
/// </summary>
public sealed class PauseBeforeCommand(Func<string, bool> matches, Func<Task> beforeCommand) : DbCommandInterceptor
{
    private int _fired;

    public bool Fired => _fired == 1;

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        await MaybePauseAsync(command);
        return result;
    }

    public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
        DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        await MaybePauseAsync(command);
        return result;
    }

    private async Task MaybePauseAsync(DbCommand command)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (matches(command.CommandText) && Interlocked.Exchange(ref _fired, 1) == 0)
        {
            await beforeCommand();
        }
    }
}
