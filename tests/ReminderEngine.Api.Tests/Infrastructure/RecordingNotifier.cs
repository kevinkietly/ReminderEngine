using System.Collections.Concurrent;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>
/// A notifier that records every message instead of delivering it. Thread-safe, so several
/// scheduler "workers" can share one and the test can count the total sends.
/// </summary>
public sealed class RecordingNotifier(Channel channel) : INotifier
{
    private readonly ConcurrentQueue<Notification> _sent = new();
    private readonly ConcurrentQueue<Func<Notification, Task<SendResult>>> _scripted = new();

    public Channel Channel { get; } = channel;

    /// <summary>Every message the scheduler asked this notifier to send, including ones that "failed".</summary>
    public IReadOnlyList<Notification> Calls => _sent.ToList();

    /// <summary>Queues outcomes for the next calls, in order. After they run out, every call succeeds.</summary>
    public void ThenReturn(params Func<Notification, SendResult>[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            _scripted.Enqueue(message => Task.FromResult(outcome(message)));
        }
    }

    /// <summary>
    /// Queues one asynchronous outcome for the next call. The test can do work while the "provider"
    /// is still busy, for example let another worker run, before the result comes back.
    /// </summary>
    public void ThenAwait(Func<Notification, Task<SendResult>> outcome) => _scripted.Enqueue(outcome);

    public async Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        return _scripted.TryDequeue(out var outcome) ? await outcome(message) : SendResult.Success($"fake-{_sent.Count}");
    }
}
