using Microsoft.Extensions.Caching.Hybrid;

namespace RequestsSystem.Core.Tests.Fakes;

/// <summary>Dictionary-backed HybridCache that records loads, removals and the options used.</summary>
internal sealed class FakeHybridCache : HybridCache
{
    private readonly Dictionary<string, object?> _entries = new(StringComparer.Ordinal);

    public int Loads { get; private set; }

    public List<string> Removed { get; } = [];

    public HybridCacheEntryOptions? LastOptions { get; private set; }

    /// <summary>Makes RemoveAsync throw, like a Redis outage.</summary>
    public bool FailRemove { get; init; }

    public override async ValueTask<T> GetOrCreateAsync<TState, T>(
        string key, TState state, Func<TState, CancellationToken, ValueTask<T>> factory,
        HybridCacheEntryOptions? options = null, IEnumerable<string>? tags = null, CancellationToken cancellationToken = default)
    {
        LastOptions = options;
        if (_entries.TryGetValue(key, out var cached))
        {
            return (T)cached!;
        }

        Loads++;
        var value = await factory(state, cancellationToken);
        _entries[key] = value;
        return value;
    }

    public override ValueTask SetAsync<T>(
        string key, T value, HybridCacheEntryOptions? options = null, IEnumerable<string>? tags = null, CancellationToken cancellationToken = default)
    {
        _entries[key] = value;
        return ValueTask.CompletedTask;
    }

    public override ValueTask RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        if (FailRemove)
        {
            throw new InvalidOperationException("cache store unreachable");
        }

        Removed.Add(key);
        _entries.Remove(key);
        return ValueTask.CompletedTask;
    }

    public override ValueTask RemoveByTagAsync(string tag, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
