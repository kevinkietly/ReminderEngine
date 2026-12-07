using System.Net;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Integration;

/// <summary>Behaviour that differs when the API runs as Development, which is how F5 / dotnet run start it.</summary>
[Collection(SqlServerTests.Name)]
public class DevelopmentEnvironmentTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task MalformedJson_InDevelopment_Returns400Not500()
    {
        // Development makes ASP.NET Core throw on unreadable bodies; the exception handler maps it back to 400.
        await using var factory = new ApiFactory(sqlServer, "Development");
        using var client = factory.CreateClient();
        using var body = new StringContent("{ \"name\": ", System.Text.Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/rules", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
