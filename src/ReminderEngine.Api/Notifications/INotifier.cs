using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Notifications;

/// <summary>Delivers a message on one channel. The scheduler picks the notifier whose <see cref="Channel"/> matches the rule.</summary>
public interface INotifier
{
    Channel Channel { get; }

    /// <summary>
    /// Sends <paramref name="message"/>. Returns a failure result instead of throwing for delivery
    /// problems; the scheduler treats an unexpected exception as a transient failure.
    /// </summary>
    Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken);
}

/// <summary>A rendered reminder, ready to deliver.</summary>
/// <param name="Channel">Email or SMS.</param>
/// <param name="To">Email address or E.164 phone number.</param>
/// <param name="Subject">Email subject. SMS ignores it.</param>
/// <param name="Body">Message text.</param>
public sealed record Notification(Channel Channel, string To, string Subject, string Body);

/// <summary>The outcome of one delivery attempt.</summary>
public sealed record SendResult
{
    private SendResult(bool succeeded, string? providerMessageId, string? error, bool isTransient)
    {
        Succeeded = succeeded;
        ProviderMessageId = providerMessageId;
        Error = error;
        IsTransient = isTransient;
    }

    public bool Succeeded { get; }

    /// <summary>The provider's id for the message, if it gives one.</summary>
    public string? ProviderMessageId { get; }

    public string? Error { get; }

    /// <summary>True if trying again later might work (a timeout, rate limit or 5xx). False for permanent errors such as an invalid number.</summary>
    public bool IsTransient { get; }

    public static SendResult Success(string? providerMessageId = null) => new(true, providerMessageId, null, false);

    public static SendResult TransientFailure(string error) => new(false, null, error, true);

    public static SendResult PermanentFailure(string error) => new(false, null, error, false);
}
