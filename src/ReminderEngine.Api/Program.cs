using System.Text.Json.Serialization;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Endpoints;
using ReminderEngine.Api.Notifications;
using ReminderEngine.Api.Scheduling;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddReminderDatabase();
builder.Services.AddNotifiers(builder.Configuration);
builder.Services.AddReminderScheduler();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// Unhandled errors and bare status codes (such as 404) come back as ProblemDetails. In Development,
// ASP.NET Core throws for unreadable request bodies, so map that to its 400 instead of a 500.
app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = ex => ex is BadHttpRequestException bad ? bad.StatusCode : StatusCodes.Status500InternalServerError,
});
app.UseStatusCodePages();

// Liveness probe used by CI smoke checks and, later, the Azure deployment.
app.MapHealthChecks("/health");

app.MapRuleEndpoints();
app.MapItemEndpoints();
app.MapSendEndpoints();
app.MapAuditEndpoints();

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
