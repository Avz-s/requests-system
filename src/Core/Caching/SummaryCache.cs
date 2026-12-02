using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;
using RequestsSystem.Core.Aggregations;

namespace RequestsSystem.Core.Caching;

/// <summary>
/// The one cached value (Q15, Q17, Q17a): the unfiltered summary. It is the dashboard's first
/// view and costs three aggregate queries over every request, while it changes only when a
/// status changes. Stored in Redis (HybridCache L2) with the local in-memory copy turned off,
/// so every API instance reads the same entry and one removal is seen by all of them.
/// Kept for at most <see cref="Expiration"/>, which also bounds staleness if a removal is missed.
/// If Redis is down, HybridCache itself logs the failure and loads from the database (Q26).
/// </summary>
public sealed partial class SummaryCache(HybridCache cache, ILogger<SummaryCache> logger)
{
    public const string Key = "summary:unfiltered:v1";

    public static readonly TimeSpan Expiration = TimeSpan.FromSeconds(60);

    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = Expiration,
        Flags = HybridCacheEntryFlags.DisableLocalCache,
    };

    public ValueTask<RequestSummaryDto> GetOrCreateAsync(
        Func<CancellationToken, ValueTask<RequestSummaryDto>> load, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(Key, load, Options, cancellationToken: cancellationToken);

    /// <summary>
    /// Call only after a status change has committed. Not cancellable, and never throws: the
    /// change is saved, so a cache failure must not turn it into an error for the client (Q26).
    /// If removal fails, the entry can be served until it expires (Redis was unreachable, so
    /// that happens only if it comes back before the expiry).
    /// </summary>
    public async ValueTask RemoveAsync()
    {
        try
        {
            await cache.RemoveAsync(Key, CancellationToken.None);
        }
#pragma warning disable CA1031 // Core does not know the cache store's exception types; any failure is handled the same way.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            LogRemoveFailed(logger, Expiration.TotalSeconds, exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Could not remove the cached summary after a status change; it may be stale for up to {ExpirySeconds} s")]
    private static partial void LogRemoveFailed(ILogger logger, double expirySeconds, Exception exception);
}
