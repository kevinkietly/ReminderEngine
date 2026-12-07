using System.Net;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Integration;

public class HealthTests(SqlServerFixture sqlServer) : ApiTestBase(sqlServer)
{
    [Fact]
    public async Task Health_ReturnsOk()
    {
        var response = await Client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
