using RequestsSystem.Core.Caching;
using StackExchange.Redis;

namespace RequestsSystem.Api.Caching;

/// <summary>
/// HybridCache with Redis as the shared second level (Q17a). The connection string "Redis"
/// is required to serve HTTP; the one-off migrate and seed modes never touch the cache.
/// </summary>
internal static class CachingSetup
{
    public const string ConnectionStringName = "Redis";

    /// <summary>Prefix for every key, so several deployments (or test runs) can share one Redis.</summary>
    public const string InstanceNameSetting = "Redis:InstanceName";

    /// <summary>
    /// Q26: with Redis down, each cache call waits this long before falling back to the database
    /// (the client default is 5 s). Redis answers in well under a millisecond when it is up.
    /// </summary>
    private const int RedisTimeoutMilliseconds = 1000;

    public static IServiceCollection AddAppCaching(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHybridCache();
        services.AddStackExchangeRedisCache(options =>
        {
            var connectionString = configuration.GetConnectionString(ConnectionStringName)
                ?? throw new InvalidOperationException($"Connection string '{ConnectionStringName}' is not set.");
            var redis = ConfigurationOptions.Parse(connectionString);
            redis.AbortOnConnectFail = false; // start even if Redis is not up yet; reconnect in the background
            redis.ConnectTimeout = RedisTimeoutMilliseconds;
            redis.SyncTimeout = RedisTimeoutMilliseconds;
            redis.AsyncTimeout = RedisTimeoutMilliseconds;
            options.ConfigurationOptions = redis;
            options.InstanceName = configuration[InstanceNameSetting] ?? "requests:";
        });
        services.AddSingleton<SummaryCache>();
        services.AddSingleton<LookupCache>();
        return services;
    }
}
