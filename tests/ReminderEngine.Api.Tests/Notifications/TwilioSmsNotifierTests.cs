using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Notifications;

/// <summary>Checks the HTTP request Twilio receives and how its replies are classified. No network: a fake handler answers.</summary>
public class TwilioSmsNotifierTests
{
    private static readonly Notification Message = new(Channel.Sms, "+15555550100", "ignored for SMS", "Renew test certificate is due.");

    private static (TwilioSmsNotifier Notifier, FakeHandler Handler) Create(HttpStatusCode status, string body)
    {
        var handler = new FakeHandler(status, body);
        var options = Options.Create(new TwilioOptions
        {
            AccountSid = "ACtest00000000000000000000000000",
            AuthToken = "test-token",
            FromNumber = "+15555550199",
        });
        return (new TwilioSmsNotifier(new HttpClient(handler), options), handler);
    }

    [Fact]
    public async Task PostsFormToTheMessagesEndpoint_WithBasicAuth()
    {
        var (notifier, handler) = Create(HttpStatusCode.Created, """{"sid": "SM123", "status": "queued"}""");

        var result = await notifier.SendAsync(Message, CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal("SM123", result.ProviderMessageId);
        Assert.Equal(HttpMethod.Post, handler.Method);
        Assert.Equal("https://api.twilio.com/2010-04-01/Accounts/ACtest00000000000000000000000000/Messages.json", handler.Uri?.ToString());
        Assert.Equal("Basic", handler.AuthScheme);
        Assert.Equal("ACtest00000000000000000000000000:test-token", Encoding.UTF8.GetString(Convert.FromBase64String(handler.AuthParameter!)));
        Assert.Equal("To=%2B15555550100&From=%2B15555550199&Body=Renew+test+certificate+is+due.", handler.Body);
    }

    [Fact]
    public async Task UnverifiedTrialNumber_IsAPermanentFailure_WithTwiliosErrorCode()
    {
        var (notifier, _) = Create(
            HttpStatusCode.BadRequest,
            """{"code": 21608, "message": "The number is unverified. Trial accounts can only send to verified numbers.", "status": 400}""");

        var result = await notifier.SendAsync(Message, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.False(result.IsTransient);
        Assert.StartsWith("Twilio 400 (error 21608): The number is unverified.", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task RateLimitAndServerErrors_AreTransient(HttpStatusCode status)
    {
        var (notifier, _) = Create(status, "not json");

        var result = await notifier.SendAsync(Message, CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.True(result.IsTransient);
    }

    [Fact]
    public async Task NetworkError_IsTransient()
    {
        var notifier = new TwilioSmsNotifier(
            new HttpClient(new ThrowingHandler()),
            Options.Create(new TwilioOptions { AccountSid = "AC1", AuthToken = "t", FromNumber = "+15555550199" }));

        var result = await notifier.SendAsync(Message, CancellationToken.None);

        Assert.True(result.IsTransient);
        Assert.Contains("unreachable", result.Error, StringComparison.Ordinal);
    }

    private sealed class FakeHandler(HttpStatusCode status, string responseBody) : HttpMessageHandler
    {
        public HttpMethod? Method { get; private set; }

        public Uri? Uri { get; private set; }

        public string? AuthScheme { get; private set; }

        public string? AuthParameter { get; private set; }

        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Method = request.Method;
            Uri = request.RequestUri;
            AuthScheme = request.Headers.Authorization?.Scheme;
            AuthParameter = request.Headers.Authorization?.Parameter;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(responseBody) };
        }
    }

    private sealed class ThrowingHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("Connection refused");
    }
}
