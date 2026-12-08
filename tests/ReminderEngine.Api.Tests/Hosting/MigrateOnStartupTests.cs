using System.Net;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Hosting;

/// <summary>The Azure deployment sets Database:MigrateOnStartup so the app creates and upgrades its own schema.</summary>
[Collection(SqlServerTests.Name)]
public class MigrateOnStartupTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task WhenEnabled_StartupCreatesTheDatabaseAndAppliesEveryMigration()
    {
        await using var factory = new ApiFactory(
            sqlServer, settings: new Dictionary<string, string?> { [DatabaseSetup.MigrateOnStartupKey] = "true" });

        using var client = factory.CreateClient(); // starts the app

        await using var db = factory.CreateDbContext();
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/rules")).StatusCode);
    }

    [Fact]
    public async Task WhenEnabled_StartingAgainOnAnUpToDateDatabase_IsHarmless()
    {
        var settings = new Dictionary<string, string?> { [DatabaseSetup.MigrateOnStartupKey] = "true" };
        await using var first = new ApiFactory(sqlServer, settings: settings);
        using (first.CreateClient())
        {
        }

        // A second app (a restart, or a second instance) against the same database.
        await using var second = new ApiFactory(sqlServer, settings: settings, sharedConnectionString: first.ConnectionString);
        using var client = second.CreateClient();

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/rules")).StatusCode);
    }

    [Fact]
    public async Task ByDefault_StartupLeavesTheDatabaseAlone()
    {
        await using var factory = new ApiFactory(sqlServer);

        using var client = factory.CreateClient();

        await using var db = factory.CreateDbContext();
        Assert.False(await db.Database.CanConnectAsync());
    }
}
