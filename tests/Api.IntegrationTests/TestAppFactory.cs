using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;
using RequestsSystem.Api.IntegrationTests;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Infrastructure.Persistence;
using RequestsSystem.Infrastructure.Seeding;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;

[assembly: AssemblyFixture(typeof(TestAppFactory))]

namespace RequestsSystem.Api.IntegrationTests;

/// <summary>
/// One real PostgreSQL container, one Redis container and one in-memory API host for the whole test run.
/// The database is migrated and loaded with a known dataset (the seeder's own generator,
/// <see cref="TestDataCount"/> rows), so tests can compute expected results in memory.
/// Tests must not change these rows; tests that write use their own rows or database.
/// Also registers test-only endpoints and captures log output for assertions.
/// </summary>
public sealed class TestAppFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const int TestDataCount = 2_000;

    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("postgres:18").Build();
    private readonly RedisContainer _redis = new RedisBuilder("redis:8-alpine").Build();

    public CapturingLoggerProvider Logs { get; } = new();

    /// <summary>Exactly the rows in the shared database.</summary>
    public SeedData TestData { get; } =
        SeedDataGenerator.Generate(TestDataCount, SeedDataGenerator.DefaultSeed, SeedDataGenerator.DefaultReferenceDate);

    /// <summary>Connection string of the shared test database (for tests that create their own database).</summary>
    public string ConnectionString => _database.GetConnectionString();

    /// <summary>Shared Redis; each API host uses its own key prefix so cached values never mix.</summary>
    public string RedisConnectionString => _redis.GetConnectionString();

    public async ValueTask InitializeAsync()
    {
        await Task.WhenAll(_database.StartAsync(), _redis.StartAsync());

        // Same path as the `setup` container: migrate, then seed.
        await using (var db = new RequestsDbContext(new DbContextOptionsBuilder<RequestsDbContext>()
            .UseNpgsql(_database.GetConnectionString())
            .Options))
        {
            await db.Database.MigrateAsync();
        }

        await using var dataSource = NpgsqlDataSource.Create(_database.GetConnectionString());
        await new RequestSeeder(dataSource).SeedAsync(TestDataCount, reset: false, onlyIfEmpty: true, CancellationToken.None);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Requests", _database.GetConnectionString());
        builder.UseSetting("ConnectionStrings:Redis", RedisConnectionString);
        builder.UseSetting("Redis:InstanceName", "shared-tests:");
        builder.UseSetting("OpenApi:Enabled", "true");
        builder.ConfigureLogging(logging => logging.AddProvider(Logs));
        builder.ConfigureTestServices(services =>
            services.AddControllers().AddApplicationPart(typeof(ErrorTestController).Assembly));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
        await _redis.DisposeAsync();
        Logs.Dispose();
    }
}
