using System.Net.Sockets;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Notifications;

/// <summary>Sends email over SMTP with MailKit. Locally it points at Mailpit, a fake inbox at http://localhost:8025.</summary>
public sealed class SmtpEmailNotifier(IOptions<SmtpOptions> options) : INotifier
{
    private readonly SmtpOptions _options = options.Value;

    public Channel Channel => Channel.Email;

    public async Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        MimeMessage mail;
        try
        {
            mail = new MimeMessage();
            mail.From.Add(new MailboxAddress(_options.FromName, _options.FromAddress));
            mail.To.Add(MailboxAddress.Parse(message.To));
            mail.Subject = message.Subject;
            mail.Body = new TextPart("plain") { Text = message.Body };
        }
        catch (ParseException ex)
        {
            return SendResult.PermanentFailure($"Invalid email address: {ex.Message}");
        }

        using var client = CreateClient(_options);
        try
        {
            await client.ConnectAsync(_options.Host, _options.Port, _options.Security, cancellationToken);
            if (!string.IsNullOrEmpty(_options.Username))
            {
                await client.AuthenticateAsync(_options.Username, _options.Password ?? "", cancellationToken);
            }

            var response = await client.SendAsync(mail, cancellationToken);
            await client.DisconnectAsync(quit: true, cancellationToken);
            return SendResult.Success(mail.MessageId ?? response);
        }
        catch (SmtpCommandException ex)
        {
            // SMTP reply codes: 4xx means "try again later", 5xx means the server won't ever accept it.
            var code = (int)ex.StatusCode;
            var error = $"SMTP {code}: {ex.Message}";
            return code is >= 400 and < 500 ? SendResult.TransientFailure(error) : SendResult.PermanentFailure(error);
        }
        catch (AuthenticationException ex)
        {
            return SendResult.PermanentFailure($"SMTP authentication failed: {ex.Message}");
        }
        catch (Exception ex) when (ex is SmtpProtocolException or ServiceNotConnectedException or IOException or SocketException
                                      or TimeoutException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            return SendResult.TransientFailure($"SMTP connection problem: {ex.Message}");
        }
    }

    /// <summary>A MailKit client configured from <paramref name="options"/>; separate so tests can check the settings.</summary>
    public static SmtpClient CreateClient(SmtpOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new SmtpClient
        {
            Timeout = options.TimeoutSeconds * 1000,
            CheckCertificateRevocation = options.CheckCertificateRevocation,
        };
    }
}
