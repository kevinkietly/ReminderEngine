using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ReminderEngine.Api.Data;

/// <summary>
/// Used only by the <c>dotnet ef</c> tool. It reads the same settings as the app does in Development
/// (appsettings files, user secrets, environment variables), so <c>dotnet ef database update</c>
/// targets the same database that <c>dotnet run</c> uses.
/// </summary>
public sealed class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<ReminderDbContext>
{
    public ReminderDbContext CreateDbContext(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddUserSecrets<DesignTimeDbContextFactory>(optional: true)
            .AddEnvironmentVariables()
            .Build();

        var options = new DbContextOptionsBuilder<ReminderDbContext>()
            .UseSqlServer(DatabaseSetup.GetConnectionString(configuration))
            .Options;
        return new ReminderDbContext(options);
    }
}
