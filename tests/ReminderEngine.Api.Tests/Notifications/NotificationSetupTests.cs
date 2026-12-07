using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Notifications;

public class NotificationSetupTests
{
    private static ServiceProvider Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection().AddLogging().AddSingleton<IConfiguration>(configuration);
        services.AddNotifiers(configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void ByDefault_BothChannelsOnlyLog()
    {
        using var provider = Build([]);

        var notifiers = provider.GetServices<INotifier>().ToList();

        Assert.Equal([Channel.Email, Channel.Sms], notifiers.Select(n => n.Channel).Order());
        Assert.All(notifiers, n => Assert.IsType<LogNotifier>(n));
    }

    [Fact]
    public void ChoosingRealProviders_RegistersThem()
    {
        using var provider = Build(new()
        {
            ["Notifications:Email"] = "Smtp",
            ["Notifications:Smtp:Host"] = "localhost",
            ["Notifications:Smtp:FromAddress"] = "reminders@example.test",
            ["Notifications:Sms"] = "Twilio",
            ["Notifications:Twilio:AccountSid"] = "AC1",
            ["Notifications:Twilio:AuthToken"] = "token",
            ["Notifications:Twilio:FromNumber"] = "+15555550199",
        });

        var types = provider.GetServices<INotifier>().Select(n => n.GetType()).ToList();

        Assert.Contains(typeof(SmtpEmailNotifier), types);
        Assert.Contains(typeof(TwilioSmsNotifier), types);
    }

    [Fact]
    public void Twilio_WithoutCredentials_FailsValidation()
    {
        using var provider = Build(new() { ["Notifications:Sms"] = "Twilio" });

        var ex = Assert.Throws<OptionsValidationException>(() => provider.GetRequiredService<IOptions<TwilioOptions>>().Value);

        Assert.Contains(ex.Failures, f => f.Contains("AuthToken", StringComparison.Ordinal));
    }
}
