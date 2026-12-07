using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ReminderEngine.Api.Contracts;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Tests.Infrastructure;

namespace ReminderEngine.Api.Tests.Integration;

/// <summary>Drives /api/rules over HTTP against a real SQL Server database.</summary>
public class RulesApiTests(SqlServerFixture sqlServer) : ApiTestBase(sqlServer)
{
    [Fact]
    public async Task Create_ValidRule_Returns201AndStoresRow()
    {
        var response = await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule());

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await ReadAsync<RuleResponse>(response);
        Assert.Equal($"http://localhost/api/rules/{created.Id}", response.Headers.Location?.ToString());
        Assert.Equal(new ConditionResponse("DaysBeforeDate", "DueDate", 3, null), created.Condition);
        Assert.Equal(new ActionResponse("Email", "Reminder: {title} is due soon."), created.Action);
        Assert.True(created.IsEnabled);
        Assert.Equal(Factory.Clock.GetUtcNow(), created.CreatedUtc);

        await using var db = Factory.CreateDbContext();
        var row = await db.Rules.SingleAsync();
        Assert.Equal(created.Id, row.Id);
        Assert.Equal(ConditionType.DaysBeforeDate, row.ConditionType);
        Assert.Null(row.ConditionDate);
        Assert.Equal(new TimeOnly(9, 0), row.SendAt);
    }

    [Fact]
    public async Task Get_CreatedRule_ReturnsSameRule()
    {
        var created = await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", Requests.FixedDateRule()));

        var fetched = await Client.GetFromJsonAsync<RuleResponse>($"/api/rules/{created.Id}");

        Assert.Equal(created, fetched);
        Assert.Equal(new DateOnly(2026, 3, 31), fetched!.Condition.Date);
        Assert.Equal("Sms", fetched.Action.Channel);
    }

    [Fact]
    public async Task Get_UnknownId_Returns404ProblemDetails()
    {
        var response = await Client.GetAsync($"/api/rules/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task List_ReturnsRulesInCreationOrder()
    {
        await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule("First"));
        Factory.Clock.Advance(TimeSpan.FromMinutes(1));
        await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule("Second"));

        var rules = await Client.GetFromJsonAsync<List<RuleResponse>>("/api/rules");

        Assert.Equal(["First", "Second"], rules!.Select(r => r.Name));
    }

    [Fact]
    public async Task Create_InvalidRule_Returns400WithEveryFieldError()
    {
        var response = await Client.PostAsJsonAsync("/api/rules", new
        {
            name = "Bad rule",
            condition = new { type = "DaysBeforeDate", field = "DueDate", days = -2 },
            action = new { channel = "Pigeon", template = "Hi" },
            timeZoneId = "Mars/Olympus_Mons",
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await ReadAsync<HttpValidationProblemDetails>(response);
        Assert.Equal(["action.channel", "condition.days", "timeZoneId"], problem.Errors.Keys.Order());

        await using var db = Factory.CreateDbContext();
        Assert.False(await db.Rules.AnyAsync());
    }

    [Fact]
    public async Task Create_MalformedJson_Returns400()
    {
        using var body = new StringContent("{ \"name\": ", System.Text.Encoding.UTF8, "application/json");

        var response = await Client.PostAsync("/api/rules", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Update_ChangesConditionType_ClearsUnusedColumns()
    {
        var created = await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule()));
        Factory.Clock.Advance(TimeSpan.FromHours(1));

        var response = await Client.PutAsJsonAsync($"/api/rules/{created.Id}", Requests.FixedDateRule());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await ReadAsync<RuleResponse>(response);
        Assert.Equal("Quarter-end review", updated.Name);
        Assert.Equal(created.CreatedUtc, updated.CreatedUtc);
        Assert.Equal(created.CreatedUtc.AddHours(1), updated.UpdatedUtc);

        await using var db = Factory.CreateDbContext();
        var row = await db.Rules.SingleAsync();
        Assert.Equal(ConditionType.OnFixedDate, row.ConditionType);
        Assert.Null(row.ConditionField);
        Assert.Null(row.ConditionDays);
    }

    [Fact]
    public async Task Update_UnknownId_Returns404()
    {
        var response = await Client.PutAsJsonAsync($"/api/rules/{Guid.NewGuid()}", Requests.DueSoonRule());

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Update_InvalidBody_Returns400AndLeavesRowUnchanged()
    {
        var created = await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule()));

        var response = await Client.PutAsJsonAsync($"/api/rules/{created.Id}", new { name = "" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(created, await Client.GetFromJsonAsync<RuleResponse>($"/api/rules/{created.Id}"));
    }

    [Fact]
    public async Task DisableThenEnable_TogglesFlag_AndRepeatingIsHarmless()
    {
        var created = await ReadAsync<RuleResponse>(await Client.PostAsJsonAsync("/api/rules", Requests.DueSoonRule()));

        var disabled = await ReadAsync<RuleResponse>(await Client.PostAsync($"/api/rules/{created.Id}/disable", null));
        var disabledAgain = await ReadAsync<RuleResponse>(await Client.PostAsync($"/api/rules/{created.Id}/disable", null));
        var enabled = await ReadAsync<RuleResponse>(await Client.PostAsync($"/api/rules/{created.Id}/enable", null));

        Assert.False(disabled.IsEnabled);
        Assert.False(disabledAgain.IsEnabled);
        Assert.True(enabled.IsEnabled);
    }

    [Fact]
    public async Task Enable_UnknownId_Returns404()
    {
        var response = await Client.PostAsync($"/api/rules/{Guid.NewGuid()}/enable", null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Database_RejectsRuleRowWithWrongConditionShape()
    {
        // The API validates first, but the CHECK constraint also protects against hand-written SQL.
        await using var db = Factory.CreateDbContext();

        var error = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Rules (Id, Name, IsEnabled, TimeZoneId, SendAt, ConditionType, ConditionField,
                               ConditionDays, ConditionDate, Channel, Template, CreatedUtc, UpdatedUtc)
            VALUES (NEWID(), N'Broken', 1, 'UTC', '09:00', 'OnFixedDate', 'DueDate',
                    3, NULL, 'Email', N'Hi', SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET())
            """));

        Assert.Contains("CK_Rules_ConditionShape", error.Message, StringComparison.Ordinal);
    }
}
