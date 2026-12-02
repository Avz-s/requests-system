using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace RequestsSystem.Api.Health;

/// <summary>
/// Reads one key from Redis. Registered as Degraded, not Unhealthy: without Redis the API
/// still answers (the summary comes from the database), so it should stay in service.
/// </summary>
internal sealed class RedisHealthCheck(IDistributedCache cache) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await cache.GetAsync("health-probe", cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
