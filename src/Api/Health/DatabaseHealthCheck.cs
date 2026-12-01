using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;

namespace RequestsSystem.Api.Health;

/// <summary>Ready only when PostgreSQL accepts a connection and answers a trivial query.</summary>
internal sealed class DatabaseHealthCheck(NpgsqlDataSource dataSource) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            await using var command = dataSource.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(cancellationToken);
            return HealthCheckResult.Healthy();
        }
        catch (NpgsqlException ex)
        {
            // The exception message is not returned to callers; only the status is.
            return HealthCheckResult.Unhealthy("Database is not reachable.", ex);
        }
    }
}
