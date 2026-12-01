using RequestsSystem.Api.Commands;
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

// Startup modes (docs/plan.md §3.2): no argument serves HTTP; `migrate` and `seed` run once and exit.
if (args is [MigrateCommand.Name, ..])
{
    await MigrateCommand.RunAsync(app.Services, CancellationToken.None);
    return 0;
}

if (args is [SeedCommand.Name, .. var seedOptions])
{
    return await SeedCommand.RunAsync(app.Services, seedOptions, CancellationToken.None);
}

// Outermost, so it records the final status even when an exception was handled.
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapControllers();
app.MapAppHealthChecks();

await app.RunAsync();
return 0;
