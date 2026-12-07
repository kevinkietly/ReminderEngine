namespace ReminderEngine.Core.Model;

/// <summary>What a rule does when it fires: send a message to the item's owner on a channel.</summary>
public sealed record ReminderAction
{
    public ReminderAction(Channel channel, string template)
    {
        if (!Enum.IsDefined(channel))
        {
            throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unknown channel.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(template);
        Channel = channel;
        Template = template;
    }

    public Channel Channel { get; }

    /// <summary>Message text. Placeholder rendering is added with the notifiers in milestone 4.</summary>
    public string Template { get; }
}
