using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Notifications;

/// <summary>
/// The default notifier for both channels: writes the message to the application log and sends
/// nothing. Safe for local runs, tests and demos without credentials.
/// </summary>
public sealed partial class LogNotifier(Channel channel, ILogger<LogNotifier> logger) : INotifier
{
    public Channel Channel { get; } = channel;

    public Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        LogMessage(logger, message.Channel, message.To, message.Subject, message.Body);
        return Task.FromResult(SendResult.Success($"log-{Guid.NewGuid():N}"));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "[{Channel} via log] To {To}: {Subject} | {Body}")]
    private static partial void LogMessage(ILogger logger, Channel channel, string to, string subject, string body);
}
