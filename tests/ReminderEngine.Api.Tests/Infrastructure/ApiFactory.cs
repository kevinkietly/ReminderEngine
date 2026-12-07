using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ReminderEngine.Api.Data;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>
/// Hosts the real API in memory (no network port) against a fresh database on the shared
/// SQL Server container, with a controllable clock.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environment;

    public ApiFactory(SqlServerFixture sqlServer, string environment = "Testing")
    {
        _environment = environment;
        ArgumentNullException.ThrowIfNull(sqlServer);
        ConnectionString = new SqlConnectionStringBuilder(sqlServer.MasterConnectionString)
        {
            InitialCatalog = $"ReminderEngine_Test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    public string ConnectionString { get; }

    public FakeClock Clock { get; } = new(new DateTimeOffset(2026, 3, 2, 17, 0, 0, TimeSpan.Zero));

    /// <summary>Creates the database and applies every migration, like <c>dotnet ef database update</c>.</summary>
    public async Task MigrateAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReminderDbContext>().Database.MigrateAsync();
    }

    /// <summary>A DbContext for arranging or checking rows directly, bypassing the API.</summary>
    public ReminderDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<ReminderDbContext>().UseSqlServer(ConnectionString).Options);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" by default. The in-memory connection string is added last, so it wins even when a
        // test runs as "Development" and appsettings.Development.json is loaded.
        builder.UseEnvironment(_environment);
        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{DatabaseSetup.ConnectionStringName}"] = ConnectionString,
        }));
        builder.ConfigureTestServices(services => services.AddSingleton<TimeProvider>(Clock));
    }

    public override async ValueTask DisposeAsync()
    {
        await using (var db = CreateDbContext())
        {
            await db.Database.EnsureDeletedAsync();
        }

        await base.DisposeAsync();
    }
}

/// <summary>A clock the test moves by hand.</summary>
public sealed class FakeClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}
