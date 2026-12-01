using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RequestsSystem.Api.IntegrationTests;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using Testcontainers.PostgreSql;

[assembly: AssemblyFixture(typeof(TestAppFactory))]

namespace RequestsSystem.Api.IntegrationTests;

/// <summary>
/// One real PostgreSQL container and one in-memory API host for the whole test run.
/// Also registers test-only endpoints and captures log output for assertions.
/// Later tasks add migrations, a small known dataset and Redis.
/// </summary>
public sealed class TestAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();

    public CapturingLoggerProvider Logs { get; } = new();

    public async ValueTask InitializeAsync() => await _database.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Requests", _database.GetConnectionString());
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ErrorTestController).Assembly));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        Logs.Dispose();
    }
}
