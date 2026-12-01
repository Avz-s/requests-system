using Microsoft.EntityFrameworkCore;
using Npgsql;
using RequestsSystem.Infrastructure.Persistence;
using RequestsSystem.Infrastructure.Seeding;

namespace RequestsSystem.Api.IntegrationTests.Seeding;

/// <summary>
/// The seeder against real PostgreSQL. Uses its own database in the shared container,
/// so the shared test database stays empty for other tests.
/// </summary>
public sealed class RequestSeederTests(TestAppFactory factory) : IAsyncLifetime
{
    private const int Count = 3_000;
    private readonly string _databaseName = "seed_tests_" + Guid.NewGuid().ToString("N");
    private NpgsqlDataSource? _dataSource;

    private NpgsqlDataSource DataSource => _dataSource ?? throw new InvalidOperationException("Not initialized.");

    public async ValueTask InitializeAsync()
    {
        await using (var admin = new NpgsqlConnection(factory.ConnectionString))
        {
            await admin.OpenAsync(TestContext.Current.CancellationToken);
            await using var create = new NpgsqlCommand($"CREATE DATABASE {_databaseName}", admin);
            await create.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var connectionString = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = _databaseName }.ConnectionString;
        await using (var db = new RequestsDbContext(new DbContextOptionsBuilder<RequestsDbContext>().UseNpgsql(connectionString).Options))
        {
            await db.Database.MigrateAsync(TestContext.Current.CancellationToken);
        }

        _dataSource = NpgsqlDataSource.Create(connectionString);
    }

    public async ValueTask DisposeAsync()
    {
        if (_dataSource is not null)
        {
            await _dataSource.DisposeAsync();
        }

        NpgsqlConnection.ClearAllPools();
        await using var admin = new NpgsqlConnection(factory.ConnectionString);
        await admin.OpenAsync();
        await using var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {_databaseName} WITH (FORCE)", admin);
        await drop.ExecuteNonQueryAsync();
    }

    [Fact]
    public async Task Seeds_requests_and_history_matching_the_generator()
    {
        var expected = SeedDataGenerator.Generate(Count, SeedDataGenerator.DefaultSeed, SeedDataGenerator.DefaultReferenceDate);

        var outcome = await new RequestSeeder(DataSource).SeedAsync(Count, reset: false, onlyIfEmpty: true, TestContext.Current.CancellationToken);

        Assert.False(outcome.Skipped);
        Assert.Equal(Count, outcome.Requests);
        Assert.Equal(expected.History.Count, outcome.HistoryRows);
        Assert.Equal(Count, await ScalarAsync<long>("SELECT count(*) FROM requests"));
        Assert.Equal(expected.History.Count, await ScalarAsync<long>("SELECT count(*) FROM request_status_history"));
        Assert.Equal(
            expected.Requests.Sum(r => (long)r.Version),
            await ScalarAsync<long>("SELECT sum(version) FROM requests"));
    }

    [Fact]
    public async Task Identity_continues_after_the_seeded_ids()
    {
        await new RequestSeeder(DataSource).SeedAsync(Count, reset: false, onlyIfEmpty: false, TestContext.Current.CancellationToken);

        var nextId = await ScalarAsync<int>("""
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            VALUES ('t', 'o', 1, 1, now(), now())
            RETURNING id
            """);

        Assert.Equal(Count + 1, nextId);
    }

    [Fact]
    public async Task If_empty_skips_when_data_exists()
    {
        var seeder = new RequestSeeder(DataSource);
        await seeder.SeedAsync(Count, reset: false, onlyIfEmpty: true, TestContext.Current.CancellationToken);

        var second = await seeder.SeedAsync(Count, reset: false, onlyIfEmpty: true, TestContext.Current.CancellationToken);

        Assert.True(second.Skipped);
        Assert.Equal(Count, await ScalarAsync<long>("SELECT count(*) FROM requests"));
    }

    [Fact]
    public async Task Reset_recreates_exactly_the_same_data()
    {
        var seeder = new RequestSeeder(DataSource);
        await seeder.SeedAsync(Count, reset: false, onlyIfEmpty: false, TestContext.Current.CancellationToken);
        var before = await ChecksumAsync();

        // Change something, then reset.
        await ScalarAsync<int>("UPDATE requests SET version = version + 1 WHERE id = 1 RETURNING id");
        await seeder.SeedAsync(Count, reset: true, onlyIfEmpty: false, TestContext.Current.CancellationToken);

        Assert.Equal(before, await ChecksumAsync());
    }

    [Fact]
    public async Task Search_uses_the_trigram_index_right_after_seeding()
    {
        await new RequestSeeder(DataSource).SeedAsync(Count, reset: false, onlyIfEmpty: false, TestContext.Current.CancellationToken);

        var plan = new List<string>();
        await using (var command = DataSource.CreateCommand("EXPLAIN SELECT id FROM requests WHERE title ILIKE '%xyzq%'"))
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                plan.Add(reader.GetString(0));
            }
        }

        Assert.True(
            plan.Exists(line => line.Contains("ix_requests_title_trgm", StringComparison.Ordinal)),
            "Plan: " + string.Join(" | ", plan));
    }

    private Task<string> ChecksumAsync() => ScalarAsync<string>("""
        SELECT md5(
            (SELECT string_agg(concat_ws('|', id, title, organization_name, status, priority, assigned_to, created_at, updated_at, version), ',' ORDER BY id) FROM requests)
            || (SELECT string_agg(concat_ws('|', id, request_id, previous_status, new_status, changed_at, changed_by), ',' ORDER BY id) FROM request_status_history))
        """);

    private async Task<T> ScalarAsync<T>(string sql)
    {
        await using var command = DataSource.CreateCommand(sql);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
