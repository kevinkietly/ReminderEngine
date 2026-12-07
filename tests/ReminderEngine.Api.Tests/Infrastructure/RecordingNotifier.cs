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
    private readonly ConcurrentQueue<Func<Notification, SendResult>> _scripted = new();

    public Channel Channel { get; } = channel;

    /// <summary>Every message the scheduler asked this notifier to send, including ones that "failed".</summary>
    public IReadOnlyList<Notification> Calls => _sent.ToList();

    /// <summary>Queues outcomes for the next calls, in order. After they run out, every call succeeds.</summary>
    public void ThenReturn(params Func<Notification, SendResult>[] outcomes)
    {
        foreach (var outcome in outcomes)
        {
            _scripted.Enqueue(outcome);
        }
    }

    public Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken)
    {
        _sent.Enqueue(message);
        var result = _scripted.TryDequeue(out var outcome) ? outcome(message) : SendResult.Success($"fake-{_sent.Count}");
        return Task.FromResult(result);
    }
}
