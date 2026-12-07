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

// In Azure the app applies its own migrations before serving (see DatabaseSetup). Off by default.
await app.MigrateIfConfiguredAsync();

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

// The production build of the React UI (web/dist) is copied into wwwroot by the deploy workflow, so the
// API and UI share one origin and need no CORS. Page routes such as /rules/new fall back to index.html for
// React Router. Unknown /api paths stay a JSON 404 rather than getting the HTML page; this more specific
// fallback wins over the catch-all one. Locally there is no wwwroot and the UI runs on the Vite dev server.
app.UseStaticFiles();
app.MapFallback("/api/{**path}", () => Results.NotFound());
app.MapFallbackToFile("index.html");

app.Run();

// Exposed so integration tests can use WebApplicationFactory<Program>.
public partial class Program;
