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

    /// <summary>Configuration key that makes the app apply pending migrations before it starts serving.</summary>
    public const string MigrateOnStartupKey = "Database:MigrateOnStartup";

    /// <summary>
    /// Applies pending EF Core migrations when <c>Database:MigrateOnStartup</c> is true (the Azure deployment
    /// sets it; local development keeps using <c>dotnet ef database update</c>). Since EF Core 9, Migrate takes
    /// a database-wide lock, so two instances starting together can't both apply the same migration.
    /// </summary>
    public static async Task MigrateIfConfiguredAsync(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Configuration.GetValue<bool>(MigrateOnStartupKey))
        {
            return;
        }

        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<ReminderDbContext>().Database.MigrateAsync();
    }
}
