namespace ReminderEngine.Api.Scheduling;

public static class SchedulerSetup
{
    public static IServiceCollection AddReminderScheduler(this IServiceCollection services)
    {
        services.AddOptions<SchedulerOptions>()
            .BindConfiguration(SchedulerOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddScoped<ReminderScheduler>();
        services.AddHostedService<SchedulerService>();
        return services;
    }
}
