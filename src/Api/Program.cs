using System.Text.Json;
using System.Text.Json.Serialization;
using RequestsSystem.Api.Caching;
using RequestsSystem.Api.Commands;
using RequestsSystem.Api.Errors;
using RequestsSystem.Api.Health;
using RequestsSystem.Api.Json;
using RequestsSystem.Api.Logging;
using RequestsSystem.Api.OpenApi;
using RequestsSystem.Api.Users;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Infrastructure;

var builder = WebApplication.CreateBuilder(args);

// Enums travel as names ("InProgress"), and error keys match the camelCase query parameters.
// MVC (controllers) and Http.Json (ProblemDetails, OpenAPI) have separate options; set both.
builder.Services.AddControllers().AddJsonOptions(options => ConfigureJson(options.JsonSerializerOptions));
builder.Services.ConfigureHttpJsonOptions(options => ConfigureJson(options.SerializerOptions));
builder.Services.AddAppProblemDetails();
builder.Services.AddAppOpenApi();
builder.Services.AddInfrastructure(builder.Configuration);
builder.Services.AddAppCaching(builder.Configuration);
builder.Services.AddScoped<RequestQueryService>();
builder.Services.AddScoped<StatusChangeService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, HeaderCurrentUser>();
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

app.UseAppOpenApi();
app.MapControllers();
app.MapAppHealthChecks();

await app.RunAsync();
return 0;

static void ConfigureJson(JsonSerializerOptions options)
{
    options.Converters.Add(new LenientNullableEnumConverterFactory(typeof(RequestStatus))); // before the standard one (Q33)
    options.Converters.Add(new JsonStringEnumConverter());
    options.DictionaryKeyPolicy = JsonNamingPolicy.CamelCase;
}
