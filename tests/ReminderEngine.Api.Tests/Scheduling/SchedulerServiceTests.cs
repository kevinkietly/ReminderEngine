using System.Net.Http.Json;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Scheduling;

/// <summary>The background worker is wired up and runs by itself when enabled.</summary>
[Collection(SqlServerTests.Name)]
public class SchedulerServiceTests(SqlServerFixture sqlServer)
{
    [Fact]
    public async Task EnabledWorker_SendsDueRemindersWithoutBeingAsked()
    {
        await using var factory = new ApiFactory(sqlServer, settings: new Dictionary<string, string?>
        {
            ["Scheduler:Enabled"] = "true",
            ["Scheduler:Interval"] = "00:00:01",
        });
        await factory.MigrateAsync();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule());
        await client.PostAsJsonAsync("/api/items", Requests.CertificateItem());

        // Wait for the send to finish, not just appear: the row exists (as Claimed) from the moment the
        // worker claims it, a few milliseconds before the result is saved.
        List<SendResponse>? sends = [];
        for (var i = 0; i < 100 && sends is not [{ Status: not "Claimed" }]; i++)
        {
            await Task.Delay(TimeSpan.FromMilliseconds(200));
            sends = await client.GetFromJsonAsync<List<SendResponse>>("/api/sends");
        }

        var send = Assert.Single(sends ?? []);
        Assert.Equal("Sent", send.Status);
        Assert.Single(factory.Email.Calls);
    }

    [Fact]
    public async Task DisabledWorker_SendsNothing()
    {
        await using var factory = new ApiFactory(sqlServer);
        await factory.MigrateAsync();
        using var client = factory.CreateClient();
        await client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule());
        await client.PostAsJsonAsync("/api/items", Requests.CertificateItem());

        await Task.Delay(TimeSpan.FromSeconds(1.5));

        Assert.Empty(factory.Email.Calls);
    }
}
