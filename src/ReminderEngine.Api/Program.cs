var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHealthChecks();

var app = builder.Build();

// Liveness probe used by CI smoke checks and, later, the Azure deployment.
app.MapHealthChecks("/health");

app.Run();

// Exposed so integration tests (milestone 3) can use WebApplicationFactory<Program>.
public partial class Program;
