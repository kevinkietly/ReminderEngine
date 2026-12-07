using System.ComponentModel.DataAnnotations;
using MailKit.Security;

namespace ReminderEngine.Api.Notifications;

public enum EmailProvider
{
    /// <summary>Write to the application log only (default).</summary>
    Log,

    /// <summary>Send through an SMTP server, such as the local Mailpit container.</summary>
    Smtp,
}

public enum SmsProvider
{
    /// <summary>Write to the application log only (default).</summary>
    Log,

    /// <summary>Send through the Twilio REST API.</summary>
    Twilio,
}

/// <summary>
/// The <c>Notifications</c> configuration section. Real providers are off unless chosen here, and
/// credentials belong in user secrets or environment variables, never in appsettings files.
/// </summary>
public sealed class NotificationOptions
{
    public const string SectionName = "Notifications";

    public EmailProvider Email { get; set; } = EmailProvider.Log;

    public SmsProvider Sms { get; set; } = SmsProvider.Log;
}

/// <summary>The <c>Notifications:Smtp</c> section, used when <see cref="NotificationOptions.Email"/> is <c>Smtp</c>.</summary>
public sealed class SmtpOptions
{
    public const string SectionName = "Notifications:Smtp";

    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    /// <summary><c>None</c> for Mailpit; <c>StartTls</c> or <c>SslOnConnect</c> for a real server.</summary>
    public SecureSocketOptions Security { get; set; } = SecureSocketOptions.StartTls;

    public string? Username { get; set; }

    public string? Password { get; set; }

    [Required]
    [EmailAddress]
    public string FromAddress { get; set; } = "";

    public string FromName { get; set; } = "Reminder Engine";

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 30;

    /// <summary>
    /// Whether TLS connections also check that the server's certificate hasn't been revoked (on by default).
    /// The certificate chain and host name are always checked. Turn this off only where the revocation
    /// lookup itself fails, as it can on macOS ("An incomplete certificate revocation check occurred").
    /// </summary>
    public bool CheckCertificateRevocation { get; set; } = true;
}

/// <summary>The <c>Notifications:Twilio</c> section, used when <see cref="NotificationOptions.Sms"/> is <c>Twilio</c>.</summary>
public sealed class TwilioOptions
{
    public const string SectionName = "Notifications:Twilio";

    [Required]
    public string AccountSid { get; set; } = "";

    [Required]
    public string AuthToken { get; set; } = "";

    /// <summary>The Twilio number to send from, in E.164 form (for example +15555550100).</summary>
    [Required]
    [RegularExpression(@"^\+[1-9]\d{6,14}$", ErrorMessage = "FromNumber must be an E.164 phone number such as +15555550100.")]
    public string FromNumber { get; set; } = "";

    /// <summary>The API root. Only tests change it.</summary>
    [Required]
    public Uri BaseAddress { get; set; } = new("https://api.twilio.com/");

    [Range(1, 300)]
    public int TimeoutSeconds { get; set; } = 30;
}
