using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Api.Scheduling;
using ReminderEngine.Core.Model;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>
/// Hosts the real API in memory (no network port) against a fresh database on the shared
/// SQL Server container, with a controllable clock.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _environment;
    private readonly Dictionary<string, string?> _settings;
    private readonly string? _webRoot;
    private readonly bool _ownsDatabase;

    /// <param name="sqlServer">The shared container.</param>
    /// <param name="environment">ASP.NET Core environment name.</param>
    /// <param name="settings">Extra configuration. The background scheduler is off unless a test turns it on.</param>
    /// <param name="webRoot">Folder to serve static files from, standing in for the deployed wwwroot.</param>
    /// <param name="sharedConnectionString">Use another factory's database (a second instance of the app) instead of a new one. It is not deleted on dispose.</param>
    public ApiFactory(
        SqlServerFixture sqlServer,
        string environment = "Testing",
        IDictionary<string, string?>? settings = null,
        string? webRoot = null,
        string? sharedConnectionString = null)
    {
        _environment = environment;
        _webRoot = webRoot;
        _settings = new Dictionary<string, string?>
        {
            ["Scheduler:Enabled"] = "false",
        };
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            _settings[key] = value;
        }

        ArgumentNullException.ThrowIfNull(sqlServer);
        _ownsDatabase = sharedConnectionString is null;
        ConnectionString = sharedConnectionString ?? new SqlConnectionStringBuilder(sqlServer.MasterConnectionString)
        {
            InitialCatalog = $"ReminderEngine_Test_{Guid.NewGuid():N}",
        }.ConnectionString;
    }

    public string ConnectionString { get; }

    public FakeClock Clock { get; } = new(new DateTimeOffset(2026, 3, 2, 17, 0, 0, TimeSpan.Zero));

    /// <summary>The scheduler's claim lease in tests (the production default).</summary>
    public static readonly TimeSpan ClaimLease = TimeSpan.FromMinutes(5);

    /// <summary>Stands in for email delivery. Records what it was asked to send.</summary>
    public RecordingNotifier Email { get; } = new(Channel.Email);

    /// <summary>Stands in for SMS delivery.</summary>
    public RecordingNotifier Sms { get; } = new(Channel.Sms);

    /// <summary>
    /// A scheduler with its own DbContext, as a separate worker process would have. Pass interceptors
    /// to pause it at an exact point and let another worker run first.
    /// </summary>
    public ReminderScheduler CreateScheduler(
        bool dryRun = false, string workerId = "test-worker", int maxAttempts = 3, params IInterceptor[] interceptors) =>
        new(
            CreateDbContext(interceptors),
            [Email, Sms],
            Clock,
            Options.Create(new SchedulerOptions { DryRun = dryRun, WorkerId = workerId, MaxAttempts = maxAttempts, ClaimLease = ClaimLease }),
            NullLogger<ReminderScheduler>.Instance);

    /// <summary>Creates the database and applies every migration, like <c>dotnet ef database update</c>.</summary>
    public async Task MigrateAsync()
    {
        using var scope = Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ReminderDbContext>().Database.MigrateAsync();
    }

    /// <summary>A DbContext for arranging or checking rows directly, bypassing the API.</summary>
    public ReminderDbContext CreateDbContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<ReminderDbContext>().UseSqlServer(ConnectionString).AddInterceptors(interceptors).Options);

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // "Testing" by default. The in-memory connection string is added last, so it wins even when a
        // test runs as "Development" and appsettings.Development.json is loaded.
        builder.UseEnvironment(_environment);
        if (_webRoot is not null)
        {
            builder.UseWebRoot(_webRoot);
        }

        builder.ConfigureAppConfiguration(config => config.AddInMemoryCollection(new Dictionary<string, string?>(_settings)
        {
            [$"ConnectionStrings:{DatabaseSetup.ConnectionStringName}"] = ConnectionString,
        }));
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<INotifier>();
            services.AddSingleton<INotifier>(Email);
            services.AddSingleton<INotifier>(Sms);
        });
    }

    public override async ValueTask DisposeAsync()
    {
        if (_ownsDatabase)
        {
            await using var db = CreateDbContext();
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
