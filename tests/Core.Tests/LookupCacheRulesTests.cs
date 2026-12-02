using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging.Abstractions;
using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.Tests.Fakes;

namespace RequestsSystem.Core.Tests;

/// <summary>
/// The filter lookups are cached for 10 minutes, local copy included (Q29). That a status change
/// removes only the summary is asserted in SummaryCacheRulesTests.
/// </summary>
public sealed class LookupCacheRulesTests
{
    private readonly FakeHybridCache _cache = new();
    private readonly FakeRequestReader _reader = new();

    [Fact]
    public async Task Each_lookup_is_loaded_once_under_its_own_key()
    {
        var queries = new RequestQueryService(
            _reader, new SummaryCache(_cache, NullLogger<SummaryCache>.Instance), new LookupCache(_cache));

        var assignees = await queries.GetAssigneesAsync(CancellationToken.None);
        await queries.GetAssigneesAsync(CancellationToken.None);
        var organizations = await queries.GetOrganizationsAsync(CancellationToken.None);
        await queries.GetOrganizationsAsync(CancellationToken.None);

        Assert.Equal(["Dana", "Noa"], assignees);
        Assert.Equal(["Org A"], organizations);
        Assert.Equal(1, _reader.AssigneeLoads);
        Assert.Equal(1, _reader.OrganizationLoads);
        Assert.Equal(TimeSpan.FromMinutes(10), _cache.LastOptions!.Expiration);
        Assert.Equal(TimeSpan.FromMinutes(10), _cache.LastOptions.LocalCacheExpiration);
        Assert.Equal(HybridCacheEntryFlags.None, _cache.LastOptions.Flags ?? HybridCacheEntryFlags.None);
    }
}
