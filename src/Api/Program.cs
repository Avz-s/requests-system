using RequestsSystem.Api.Errors;
using RequestsSystem.Api.Health;
using RequestsSystem.Api.Logging;
using RequestsSystem.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddAppProblemDetails();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAppHealthChecks();

var app = builder.Build();

// Outermost, so it records the final status even when an exception was handled.
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();
app.MapAppHealthChecks();

await app.RunAsync();
