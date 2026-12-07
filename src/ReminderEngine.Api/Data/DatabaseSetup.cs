using Microsoft.EntityFrameworkCore;

namespace ReminderEngine.Api.Data;

public static class DatabaseSetup
{
    public const string ConnectionStringName = "ReminderEngine";

    public static string GetConnectionString(IConfiguration configuration) =>
        configuration.GetConnectionString(ConnectionStringName)
        ?? throw new InvalidOperationException(
            $"Connection string '{ConnectionStringName}' is missing. Set ConnectionStrings:{ConnectionStringName} "
            + "in appsettings.Development.json, user secrets or the environment.");

    public static IServiceCollection AddReminderDatabase(this IServiceCollection services)
    {
        // The connection string is read when the first DbContext is created, not at startup, so tests
        // can override it and the /health endpoint works without a database.
        services.AddDbContext<ReminderDbContext>((sp, options) =>
            options.UseSqlServer(
                GetConnectionString(sp.GetRequiredService<IConfiguration>()),
                sql => sql.EnableRetryOnFailure()));
        return services;
    }
}
