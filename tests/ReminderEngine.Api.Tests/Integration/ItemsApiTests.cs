using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Integration;

/// <summary>Drives /api/items over HTTP against a real SQL Server database.</summary>
public class ItemsApiTests(SqlServerFixture sqlServer) : ApiTestBase(sqlServer)
{
    [Fact]
    public async Task Create_ItemWithDates_StoresOneRowPerDate()
    {
        var response = await Client.PostAsJsonAsync("/api/items", new
        {
            title = "Synthetic invoice INV-0001",
            owner = new { name = "Test Owner", email = "owner@example.com" },
            dates = new Dictionary<string, string> { ["DueDate"] = "2026-03-05", ["IssuedDate"] = "2026-02-03" },
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync<ItemResponse>(response);
        Assert.Equal(new DateOnly(2026, 3, 5), created.Dates["DueDate"]);
        Assert.Equal(new OwnerResponse("Test Owner", "owner@example.com", null), created.Owner);

        await using var db = Factory.CreateDbContext();
        Assert.Equal(2, await db.Set<Data.ItemDateEntity>().CountAsync(d => d.ItemId == created.Id));
    }

    [Fact]
    public async Task Get_CreatedItem_ReturnsItsDates()
    {
        var created = await ReadAsync<ItemResponse>(await Client.PostAsJsonAsync("/api/items", Requests.CertificateItem()));

        var fetched = await Client.GetFromJsonAsync<ItemResponse>($"/api/items/{created.Id}");

        Assert.Equal("Renew test certificate", fetched!.Title);
        Assert.Equal(created.Dates, fetched.Dates);
    }

    [Fact]
    public async Task List_ReturnsCreatedItems()
    {
        await Client.PostAsJsonAsync("/api/items", Requests.CertificateItem());
        await Client.PostAsJsonAsync("/api/items", Requests.CertificateItem());

        var items = await Client.GetFromJsonAsync<List<ItemResponse>>("/api/items");

        Assert.Equal(2, items!.Count);
        Assert.All(items, i => Assert.Single(i.Dates));
    }

    [Fact]
    public async Task Get_UnknownId_Returns404()
    {
        var response = await Client.GetAsync($"/api/items/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Create_InvalidItem_Returns400()
    {
        var response = await Client.PostAsJsonAsync("/api/items", new
        {
            title = "",
            owner = new { name = "Test Owner", phone = "555-0100" },
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync<HttpValidationProblemDetails>(response);
        Assert.Equal(["owner.phone", "title"], problem.Errors.Keys.Order());
    }
}
