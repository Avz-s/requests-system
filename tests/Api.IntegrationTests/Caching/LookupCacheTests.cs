using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Caching;
using StackExchange.Redis;

namespace RequestsSystem.Api.IntegrationTests.Caching;

/// <summary>
/// The filter lookups in Redis (Q29): stored with a 10-minute expiry and shared by instances.
/// A name is changed with SQL (the app itself never changes one) to tell a cached list from a fresh one.
/// </summary>
public sealed class LookupCacheTests(TestAppFactory shared)
{
    private const string Organizations = "/api/lookups/organizations";

    [Fact]
    public async Task Organizations_are_cached_in_redis_and_another_instance_reads_that_entry()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        await using var instanceB = app.CreateInstance();
        using var clientA = app.CreateClient();
        using var clientB = app.CreateClient(instance: instanceB);

        var cached = await ApiJson.GetAsync<List<string>>(clientA, Organizations);
        await using (var redis = await ConnectionMultiplexer.ConnectAsync(app.RedisConnectionString))
        {
            var ttl = await redis.GetDatabase().KeyTimeToLiveAsync(app.RedisInstanceName + LookupCache.OrganizationsKey);
            Assert.NotNull(ttl);
            Assert.InRange(ttl.Value, TimeSpan.FromMinutes(9), TimeSpan.FromMinutes(10));
        }

        await using (var rename = app.DataSource.CreateCommand(
            "UPDATE requests SET organization_name = 'Renamed Behind The Cache' WHERE id = (SELECT min(id) FROM requests)"))
        {
            Assert.Equal(1, await rename.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
        }

        // B has no local copy yet, so this comes from A's Redis entry, not the database.
        Assert.Equal(cached, await ApiJson.GetAsync<List<string>>(clientB, Organizations));
    }
}
