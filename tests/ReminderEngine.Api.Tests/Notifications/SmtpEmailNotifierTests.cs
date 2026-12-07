using System.Net.Http.Json;
using System.Text.Json;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using MailKit.Security;
using Microsoft.Extensions.Options;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Notifications;

/// <summary>Sends real SMTP to Mailpit (a fake inbox) in Docker, then reads the inbox through Mailpit's API.</summary>
public sealed class SmtpEmailNotifierTests : IAsyncLifetime
{
    private readonly IContainer _mailpit = new ContainerBuilder("axllent/mailpit:v1.34")
        .WithPortBinding(1025, true)
        .WithPortBinding(8025, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(8025).ForPath("/livez")))
        .Build();

    public Task InitializeAsync() => _mailpit.StartAsync();

    public Task DisposeAsync() => _mailpit.DisposeAsync().AsTask();

    private SmtpEmailNotifier Create(int? port = null) => new(Options.Create(new SmtpOptions
    {
        Host = _mailpit.Hostname,
        Port = port ?? _mailpit.GetMappedPublicPort(1025),
        Security = SecureSocketOptions.None,
        FromAddress = "reminders@example.test",
        TimeoutSeconds = 5,
    }));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Client_FollowsTheRevocationCheckSetting(bool check)
    {
        using var client = SmtpEmailNotifier.CreateClient(new SmtpOptions { CheckCertificateRevocation = check, TimeoutSeconds = 7 });

        Assert.Equal((check, 7000), (client.CheckCertificateRevocation, client.Timeout));
    }

    [Fact]
    public void RevocationCheck_IsOnByDefault()
    {
        Assert.True(new SmtpOptions().CheckCertificateRevocation);
    }

    [Fact]
    public async Task DeliversToTheInbox()
    {
        var result = await Create().SendAsync(
            new Notification(Channel.Email, "owner@example.test", "Certificate due in 3 days", "Reminder: Renew test certificate is due soon."),
            CancellationToken.None);

        Assert.True(result.Succeeded, result.Error);
        using var http = new HttpClient { BaseAddress = new Uri($"http://{_mailpit.Hostname}:{_mailpit.GetMappedPublicPort(8025)}") };
        var inbox = await http.GetFromJsonAsync<JsonElement>("/api/v1/messages");
        var message = Assert.Single(inbox.GetProperty("messages").EnumerateArray());
        Assert.Equal("Certificate due in 3 days", message.GetProperty("Subject").GetString());
        Assert.Equal("owner@example.test", message.GetProperty("To")[0].GetProperty("Address").GetString());
        Assert.Equal("reminders@example.test", message.GetProperty("From").GetProperty("Address").GetString());
    }

    [Fact]
    public async Task InvalidAddress_IsAPermanentFailure()
    {
        var result = await Create().SendAsync(new Notification(Channel.Email, "not an address", "s", "b"), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.False(result.IsTransient);
    }

    [Fact]
    public async Task ServerUnreachable_IsTransient()
    {
        // The HTTP port speaks HTTP, not SMTP, so the SMTP handshake fails like a broken server would.
        var result = await Create(port: _mailpit.GetMappedPublicPort(8025)).SendAsync(
            new Notification(Channel.Email, "owner@example.test", "s", "b"), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.True(result.IsTransient, result.Error);
    }
}
