using Microsoft.Extensions.Options;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Notifications;

public static class NotificationSetup
{
    /// <summary>
    /// Registers one <see cref="INotifier"/> per channel, chosen by the <c>Notifications</c> section.
    /// Both default to <see cref="LogNotifier"/>; a real provider's settings are validated at startup.
    /// </summary>
    public static IServiceCollection AddNotifiers(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(NotificationOptions.SectionName).Get<NotificationOptions>() ?? new NotificationOptions();

        if (options.Email == EmailProvider.Smtp)
        {
            services.AddOptions<SmtpOptions>().BindConfiguration(SmtpOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
            services.AddSingleton<INotifier, SmtpEmailNotifier>();
        }
        else
        {
            services.AddSingleton<INotifier>(sp => new LogNotifier(Channel.Email, sp.GetRequiredService<ILogger<LogNotifier>>()));
        }

        if (options.Sms == SmsProvider.Twilio)
        {
            services.AddOptions<TwilioOptions>().BindConfiguration(TwilioOptions.SectionName).ValidateDataAnnotations().ValidateOnStart();
            services.AddHttpClient<TwilioSmsNotifier>((sp, http) =>
                http.Timeout = TimeSpan.FromSeconds(sp.GetRequiredService<IOptions<TwilioOptions>>().Value.TimeoutSeconds));
            // Transient, so each run gets a client from the factory and DNS changes are picked up.
            services.AddTransient<INotifier>(sp => sp.GetRequiredService<TwilioSmsNotifier>());
        }
        else
        {
            services.AddSingleton<INotifier>(sp => new LogNotifier(Channel.Sms, sp.GetRequiredService<ILogger<LogNotifier>>()));
        }

        return services;
    }
}
