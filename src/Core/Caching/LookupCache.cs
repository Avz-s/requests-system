using Microsoft.Extensions.Caching.Hybrid;

namespace RequestsSystem.Core.Caching;

/// <summary>
/// The filter lookups (distinct handlers and organizations), cached for <see cref="Expiration"/>
/// (Q29). Each costs a full scan (about 50 ms on 100,000 rows, docs/performance.md) and the app
/// asks for both whenever it opens. Nothing in the system changes a name (Q07: status changes
/// only), so nothing removes these entries and the local in-memory copy is safe to keep; only a
/// reseed with different data could make them stale, for at most the expiry.
/// </summary>
public sealed class LookupCache(HybridCache cache)
{
    public const string AssigneesKey = "lookups:assignees:v1";

    public const string OrganizationsKey = "lookups:organizations:v1";

    public static readonly TimeSpan Expiration = TimeSpan.FromMinutes(10);

    private static readonly HybridCacheEntryOptions Options = new()
    {
        Expiration = Expiration,
        LocalCacheExpiration = Expiration,
    };

    public ValueTask<IReadOnlyList<string>> GetOrCreateAsync(
        string key, Func<CancellationToken, ValueTask<IReadOnlyList<string>>> load, CancellationToken cancellationToken) =>
        cache.GetOrCreateAsync(key, load, Options, cancellationToken: cancellationToken);
}
