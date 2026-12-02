using Microsoft.EntityFrameworkCore;
using Npgsql;
using RequestsSystem.Infrastructure.Persistence;
using RequestsSystem.Infrastructure.Seeding;

namespace RequestsSystem.Api.IntegrationTests.TestSupport;

/// <summary>
/// A fresh database (in the shared container) with a small known dataset, plus an API host
/// on it. For tests that write, so they never disturb the shared read-only dataset or each other.
/// </summary>
public sealed class WritableApp : IAsyncDisposable
{
    public const string DefaultUser = "Test User";

    private readonly string _adminConnectionString;
    private readonly string _databaseName;

    private WritableApp(string adminConnectionString, string databaseName, string connectionString, string redisConnectionString, SeedData data)
    {
        _adminConnectionString = adminConnectionString;
        _databaseName = databaseName;
        Data = data;
        DataSource = NpgsqlDataSource.Create(connectionString);
        ConnectionString = connectionString;
        RedisConnectionString = redisConnectionString;
        Factory = CreateInstance();
    }

    public IsolatedAppFactory Factory { get; }

    public string ConnectionString { get; }

    public string RedisConnectionString { get; }

    /// <summary>Key prefix in the shared Redis, unique to this database.</summary>
    public string RedisInstanceName => _databaseName + ":";

    public NpgsqlDataSource DataSource { get; }

    /// <summary>The rows as seeded, before the test changed anything.</summary>
    public SeedData Data { get; }

    public static async Task<WritableApp> CreateAsync(TestAppFactory shared, int requestCount = 300)
    {
        ArgumentNullException.ThrowIfNull(shared);
        var databaseName = "write_tests_" + Guid.NewGuid().ToString("N");
        await using (var admin = new NpgsqlConnection(shared.ConnectionString))
        {
            await admin.OpenAsync();
            await using var create = new NpgsqlCommand($"CREATE DATABASE {databaseName}", admin);
            await create.ExecuteNonQueryAsync();
        }

        var connectionString = new NpgsqlConnectionStringBuilder(shared.ConnectionString) { Database = databaseName }.ConnectionString;
        await using (var db = new RequestsDbContext(new DbContextOptionsBuilder<RequestsDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync();
        }

        await using (var seedSource = NpgsqlDataSource.Create(connectionString))
        {
            await new RequestSeeder(seedSource).SeedAsync(requestCount, reset: false, onlyIfEmpty: false, CancellationToken.None);
        }

        var data = SeedDataGenerator.Generate(requestCount, SeedDataGenerator.DefaultSeed, SeedDataGenerator.DefaultReferenceDate);
        return new WritableApp(shared.ConnectionString, databaseName, connectionString, shared.RedisConnectionString, data);
    }

    /// <summary>Another API host on the same database and Redis entries, like a second instance. Caller disposes.</summary>
    public IsolatedAppFactory CreateInstance(string? redisConnectionString = null) =>
        new(ConnectionString, redisConnectionString ?? RedisConnectionString, RedisInstanceName);

    /// <summary>A client that sends X-User-Name the way the Angular app will: percent-encoded UTF-8 (Q25).</summary>
    public HttpClient CreateClient(string? userName = DefaultUser, IsolatedAppFactory? instance = null)
    {
        var client = (instance ?? Factory).CreateClient();
        if (userName is not null)
        {
            client.DefaultRequestHeaders.Add("X-User-Name", Uri.EscapeDataString(userName));
        }

        return client;
    }

    public async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        await DataSource.DisposeAsync();
        await using var admin = new NpgsqlConnection(_adminConnectionString);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_databaseName} WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }
}
