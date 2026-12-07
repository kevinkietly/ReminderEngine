using System.Text.Json.Serialization;
using ReminderEngine.Api.Data;
using ReminderEngine.Api.Endpoints;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();
builder.Services.AddProblemDetails();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddReminderDatabase();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var app = builder.Build();

// Unhandled errors and bare status codes (404, 400 for unreadable JSON) come back as ProblemDetails.
app.UseExceptionHandler();
app.UseStatusCodePages();

// Liveness probe used by CI smoke checks and, later, the Azure deployment.
app.MapHealthChecks("/health");

app.MapRuleEndpoints();
app.MapItemEndpoints();

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
