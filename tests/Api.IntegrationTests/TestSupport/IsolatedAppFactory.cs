using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging;

namespace RequestsSystem.Api.IntegrationTests.TestSupport;

/// <summary>
/// An API host pointed at its own database and Redis key prefix, for tests that change data.
/// Two hosts with the same settings behave like two instances behind a load balancer.
/// </summary>
public sealed class IsolatedAppFactory(string connectionString, string redisConnectionString, string redisInstanceName)
    : WebApplicationFactory<Program>
{
    public CapturingLoggerProvider Logs { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Requests", connectionString);
        builder.UseSetting("ConnectionStrings:Redis", redisConnectionString);
        builder.UseSetting("Redis:InstanceName", redisInstanceName);
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        Logs.Dispose();
    }
}
