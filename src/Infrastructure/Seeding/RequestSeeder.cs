using System.Diagnostics;
using Npgsql;
using NpgsqlTypes;

namespace RequestsSystem.Infrastructure.Seeding;

/// <summary>
/// Loads generated data with binary COPY in one transaction (all or nothing), then
/// prepares the tables for querying. Used by `seed` (Compose `setup` and the reset command).
/// </summary>
public sealed class RequestSeeder(NpgsqlDataSource dataSource)
{
    /// <param name="reset">Delete all requests and history first.</param>
    /// <param name="onlyIfEmpty">Do nothing when requests already exist (used on every `compose up`).</param>
    public async Task<SeedOutcome> SeedAsync(int count, bool reset, bool onlyIfEmpty, CancellationToken cancellationToken)
    {
        if (reset && onlyIfEmpty)
        {
            throw new ArgumentException("Reset and only-if-empty cannot be combined.", nameof(reset));
        }

        var started = Stopwatch.GetTimestamp();
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);

        if (onlyIfEmpty && await ScalarAsync<bool>(connection, "SELECT EXISTS (SELECT 1 FROM requests)", cancellationToken))
        {
            return new SeedOutcome(true, 0, 0, Stopwatch.GetElapsedTime(started));
        }

        var data = SeedDataGenerator.Generate(count, SeedDataGenerator.DefaultSeed, SeedDataGenerator.DefaultReferenceDate);

        await using (var transaction = await connection.BeginTransactionAsync(cancellationToken))
        {
            if (reset)
            {
                await ExecuteAsync(connection, "TRUNCATE request_status_history, requests RESTART IDENTITY", cancellationToken);
            }

            await CopyRequestsAsync(connection, data, cancellationToken);
            await CopyHistoryAsync(connection, data, cancellationToken);

            // COPY wrote explicit ids, so move the identity sequence past them.
            await ExecuteAsync(connection, "SELECT setval(pg_get_serial_sequence('requests', 'id'), (SELECT max(id) FROM requests))", cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }

        await PrepareForQueriesAsync(connection, cancellationToken);
        return new SeedOutcome(false, data.Requests.Count, data.History.Count, Stopwatch.GetElapsedTime(started));
    }

    private static async Task CopyRequestsAsync(NpgsqlConnection connection, SeedData data, CancellationToken cancellationToken)
    {
        // COPY writes the given ids into the GENERATED ALWAYS identity column (like OVERRIDING SYSTEM VALUE).
        await using var writer = await connection.BeginBinaryImportAsync(
            "COPY requests (id, title, organization_name, status, priority, assigned_to, created_at, updated_at, version) FROM STDIN (FORMAT BINARY)",
            cancellationToken);

        foreach (var request in data.Requests)
        {
            await writer.StartRowAsync(cancellationToken);
            await writer.WriteAsync(request.Id, NpgsqlDbType.Integer, cancellationToken);
            await writer.WriteAsync(request.Title, NpgsqlDbType.Varchar, cancellationToken);
            await writer.WriteAsync(request.OrganizationName, NpgsqlDbType.Varchar, cancellationToken);
            await writer.WriteAsync((short)request.Status, NpgsqlDbType.Smallint, cancellationToken);
            await writer.WriteAsync((short)request.Priority, NpgsqlDbType.Smallint, cancellationToken);
            if (request.AssignedTo is null)
            {
                await writer.WriteNullAsync(cancellationToken);
            }
            else
            {
                await writer.WriteAsync(request.AssignedTo, NpgsqlDbType.Varchar, cancellationToken);
            }

            await writer.WriteAsync(request.CreatedAt, NpgsqlDbType.TimestampTz, cancellationToken);
            await writer.WriteAsync(request.UpdatedAt, NpgsqlDbType.TimestampTz, cancellationToken);
            await writer.WriteAsync(request.Version, NpgsqlDbType.Integer, cancellationToken);
        }

        await writer.CompleteAsync(cancellationToken);
    }

    private static async Task CopyHistoryAsync(NpgsqlConnection connection, SeedData data, CancellationToken cancellationToken)
    {
        await using var writer = await connection.BeginBinaryImportAsync(
            "COPY request_status_history (request_id, previous_status, new_status, changed_at, changed_by) FROM STDIN (FORMAT BINARY)",
            cancellationToken);

        foreach (var change in data.History)
        {
            await writer.StartRowAsync(cancellationToken);
            await writer.WriteAsync(change.RequestId, NpgsqlDbType.Integer, cancellationToken);
            await writer.WriteAsync((short)change.PreviousStatus, NpgsqlDbType.Smallint, cancellationToken);
            await writer.WriteAsync((short)change.NewStatus, NpgsqlDbType.Smallint, cancellationToken);
            await writer.WriteAsync(change.ChangedAt, NpgsqlDbType.TimestampTz, cancellationToken);
            await writer.WriteAsync(change.ChangedBy, NpgsqlDbType.Varchar, cancellationToken);
        }

        await writer.CompleteAsync(cancellationToken);
    }

    /// <summary>
    /// Rows loaded after a GIN index was built sit in its pending list, and the planner then
    /// avoids the index; ANALYZE does not flush it (found in T4). Flush every GIN index, then
    /// refresh statistics so the first queries get good plans.
    /// </summary>
    private static async Task PrepareForQueriesAsync(NpgsqlConnection connection, CancellationToken cancellationToken)
    {
        await ExecuteAsync(
            connection,
            """
            SELECT gin_clean_pending_list(i.indexrelid)
            FROM pg_index i
            JOIN pg_class c ON c.oid = i.indexrelid
            JOIN pg_am a ON a.oid = c.relam
            WHERE i.indrelid = 'requests'::regclass AND a.amname = 'gin'
            """,
            cancellationToken);
        await ExecuteAsync(connection, "ANALYZE requests", cancellationToken);
        await ExecuteAsync(connection, "ANALYZE request_status_history", cancellationToken);
    }

    private static async Task ExecuteAsync(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<T> ScalarAsync<T>(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        return (T)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
