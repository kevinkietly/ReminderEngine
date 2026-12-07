using Testcontainers.MsSql;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>
/// Starts one real SQL Server 2022 container (via Docker) for the whole test run. Each test gets
/// its own database on it, created by the EF Core migrations, so tests can't see each other's rows.
/// </summary>
public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

    /// <summary>Connection string for the container's <c>master</c> database.</summary>
    public string MasterConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<SqlServerFixture>
{
    public const string Name = "SQL Server";
}
