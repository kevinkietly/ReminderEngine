using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Notifications;

/// <summary>
/// Sends SMS through Twilio's REST API with a plain <see cref="HttpClient"/> (no SDK), which keeps the
/// request visible and lets tests swap in a fake handler. A trial account can only text verified numbers.
/// </summary>
public sealed class TwilioSmsNotifier(HttpClient http, IOptions<TwilioOptions> options) : INotifier
{
    private readonly TwilioOptions _options = options.Value;

    public Channel Channel => Channel.Sms;

    public async Task<SendResult> SendAsync(Notification message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);

        var url = new Uri(_options.BaseAddress, $"2010-04-01/Accounts/{Uri.EscapeDataString(_options.AccountSid)}/Messages.json");
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["To"] = message.To,
                ["From"] = _options.FromNumber,
                ["Body"] = message.Body,
            }),
        };
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.AccountSid}:{_options.AuthToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);

        HttpResponseMessage response;
        try
        {
            response = await http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException ex)
        {
            return SendResult.TransientFailure($"Twilio unreachable: {ex.Message}");
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return SendResult.TransientFailure("Twilio request timed out.");
        }

        using (response)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return SendResult.Success(ReadString(body, "sid"));
            }

            // Twilio errors look like {"code": 21608, "message": "...", "status": 400}.
            var error = $"Twilio {(int)response.StatusCode}"
                + (ReadString(body, "code") is { } code ? $" (error {code})" : "")
                + (ReadString(body, "message") is { } text ? $": {text}" : "");
            var transient = response.StatusCode == HttpStatusCode.TooManyRequests || (int)response.StatusCode >= 500;
            return transient ? SendResult.TransientFailure(error) : SendResult.PermanentFailure(error);
        }
    }

    private static string? ReadString(string json, string property)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty(property, out var value)
                ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
