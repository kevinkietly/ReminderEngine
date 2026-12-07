namespace ReminderEngine.Core.Model;

/// <summary>Who a reminder goes to. Either address may be missing.</summary>
/// <param name="Name">Display name, for example "Test Owner".</param>
/// <param name="Email">Email address, or <c>null</c> if the contact has none.</param>
/// <param name="Phone">Phone number in E.164 form, or <c>null</c> if the contact has none.</param>
public sealed record Contact(string Name, string? Email = null, string? Phone = null)
{
    /// <summary>The address to use for <paramref name="channel"/>, or <c>null</c> if there is none.</summary>
    public string? AddressFor(Channel channel) => channel switch
    {
        Channel.Email => string.IsNullOrWhiteSpace(Email) ? null : Email,
        Channel.Sms => string.IsNullOrWhiteSpace(Phone) ? null : Phone,
        _ => throw new ArgumentOutOfRangeException(nameof(channel), channel, "Unknown channel."),
    };
}
