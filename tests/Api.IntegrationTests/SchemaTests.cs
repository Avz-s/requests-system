using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Api.IntegrationTests;

/// <summary>
/// The migration produces the schema T4 promises. Data written here is rolled back,
/// so other tests see an empty database.
/// </summary>
public sealed class SchemaTests(TestAppFactory factory)
{
    private NpgsqlDataSource DataSource => factory.Services.GetRequiredService<NpgsqlDataSource>();

    [Fact]
    public async Task All_migrations_are_applied()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<RequestsDbContext>();

        var pending = await db.Database.GetPendingMigrationsAsync(TestContext.Current.CancellationToken);
        var applied = await db.Database.GetAppliedMigrationsAsync(TestContext.Current.CancellationToken);

        Assert.Empty(pending);
        Assert.NotEmpty(applied);
    }

    [Fact]
    public async Task New_request_starts_at_version_1()
    {
        await using var connection = await OpenInRolledBackTransactionAsync();

        var version = await ScalarAsync<int>(connection, """
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            VALUES ('t', 'o', 1, 1, now(), now())
            RETURNING version
            """);

        Assert.Equal(1, version);
    }

    [Theory]
    [InlineData("status", 9)]
    [InlineData("priority", 0)]
    public async Task Check_constraints_reject_unknown_enum_values(string column, int value)
    {
        await using var connection = await OpenInRolledBackTransactionAsync();
        var status = column == "status" ? value : 1;
        var priority = column == "priority" ? value : 1;

        var error = await Assert.ThrowsAsync<PostgresException>(() => ScalarAsync<int>(connection, $"""
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            VALUES ('t', 'o', {status}, {priority}, now(), now())
            RETURNING id
            """));

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [Fact]
    public async Task Title_sorts_with_ICU_collation_case_adjacent_and_Hebrew_after_Latin()
    {
        await using var connection = await OpenInRolledBackTransactionAsync();
        await ExecuteAsync(connection, """
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            SELECT t, 'schema-sort-test', 1, 1, now(), now()
            FROM unnest(ARRAY['banana', 'Zebra', 'apple', 'אבטחה', 'Apple']) AS t
            """);

        var titles = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT title FROM requests WHERE organization_name = 'schema-sort-test' ORDER BY title, id", connection))
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                titles.Add(reader.GetString(0));
            }
        }

        // Byte order ("C") would give Apple, Zebra, apple, banana, אבטחה.
        Assert.Equal(["apple", "Apple", "banana", "Zebra", "אבטחה"], titles);
    }

    [Theory]
    [InlineData("title", "%ppl%", "ix_requests_title_trgm")]
    [InlineData("title", "%בטח%", "ix_requests_title_trgm")]
    [InlineData("organization_name", "%ppl%", "ix_requests_organization_name_trgm")]
    public async Task Substring_search_can_use_trigram_index(string column, string pattern, string expectedIndex)
    {
        await using var connection = await OpenInRolledBackTransactionAsync();

        // Enough rows (rolled back afterwards) that the planner prefers a selective index over scanning.
        // Rows inserted after a GIN index is built wait in its "pending list", which the planner
        // costs as expensive; ANALYZE does not flush it, so flush it explicitly (the seeder must too).
        // Plans on the full 100,000 rows are measured in T13.
        await ExecuteAsync(connection, """
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            SELECT 'Request number ' || i, 'Organization ' || i, 1, 1, now(), now()
            FROM generate_series(1, 5000) AS i;
            INSERT INTO requests (title, organization_name, status, priority, created_at, updated_at)
            VALUES ('Apple order', 'Apple Ltd', 1, 1, now(), now()),
                   ('בקשת אבטחה', 'עמותה', 1, 1, now(), now());
            SELECT gin_clean_pending_list('ix_requests_title_trgm'::regclass);
            SELECT gin_clean_pending_list('ix_requests_organization_name_trgm'::regclass);
            ANALYZE requests;
            """);
        await using var command = new NpgsqlCommand($"EXPLAIN SELECT id FROM requests WHERE {column} ILIKE @pattern", connection);
        command.Parameters.AddWithValue("pattern", pattern);
        var plan = new List<string>();
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                plan.Add(reader.GetString(0));
            }
        }

        Assert.True(
            plan.Exists(line => line.Contains(expectedIndex, StringComparison.Ordinal)),
            "Plan: " + string.Join(" | ", plan));
    }

    /// <summary>Opens a connection with a transaction that is rolled back when the connection is disposed.</summary>
    private async Task<NpgsqlConnection> OpenInRolledBackTransactionAsync()
    {
        var connection = await DataSource.OpenConnectionAsync(TestContext.Current.CancellationToken);
        await ExecuteAsync(connection, "BEGIN");
        return connection;
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }

    private static async Task<T> ScalarAsync<T>(NpgsqlConnection connection, string sql)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }
}
