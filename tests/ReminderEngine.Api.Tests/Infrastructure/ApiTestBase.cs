using System.Net.Http.Json;

namespace ReminderEngine.Api.Tests.Infrastructure;

/// <summary>Gives each test its own migrated database (xUnit creates a new instance per test) and an <see cref="HttpClient"/> for the API.</summary>
[Collection(SqlServerTests.Name)]
public abstract class ApiTestBase(SqlServerFixture sqlServer) : IAsyncLifetime
{
    protected ApiFactory Factory { get; } = new(sqlServer);

    protected HttpClient Client { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Factory.MigrateAsync();
        Client = Factory.CreateClient();
    }

    public async Task DisposeAsync()
    {
        Client.Dispose();
        await Factory.DisposeAsync();
    }

    protected static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var value = await response.Content.ReadFromJsonAsync<T>();
        Assert.NotNull(value);
        return value;
    }
}
