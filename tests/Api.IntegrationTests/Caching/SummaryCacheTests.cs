using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using RequestsSystem.Api.IntegrationTests.StatusChanges;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Domain;
using StackExchange.Redis;
using Testcontainers.Redis;

namespace RequestsSystem.Api.IntegrationTests.Caching;

/// <summary>
/// The unfiltered summary in Redis (Q15, Q17, Q17a): served from the cache, removed after a
/// committed change, shared by all instances, and replaced by the database when Redis is down.
/// To tell a cached answer from a fresh one, some tests change a row with SQL, bypassing the API
/// (and so the invalidation): the cached summary keeps the old count until something removes it.
/// </summary>
public sealed class SummaryCacheTests(TestAppFactory shared)
{
    private const string Summary = "/api/requests/aggregations";

    [Fact]
    public async Task Unfiltered_summary_is_cached_in_redis_and_removed_after_a_status_change()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        using var client = app.CreateClient();
        var (sqlTarget, apiTarget) = TwoInProgress(app);

        var before = await ApiJson.GetAsync<RequestSummaryDto>(client, Summary);
        await using (var redis = await ConnectionMultiplexer.ConnectAsync(app.RedisConnectionString))
        {
            var ttl = await redis.GetDatabase().KeyTimeToLiveAsync(app.RedisInstanceName + SummaryCache.Key);
            Assert.NotNull(ttl);
            Assert.InRange(ttl.Value, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(60));
        }

        // Changed behind the API's back: the cached summary does not see it, a filtered one does.
        await CompleteWithSqlAsync(app, sqlTarget.Id);
        Assert.Equal(before, await ApiJson.GetAsync<RequestSummaryDto>(client, Summary), SummaryComparer.Instance);
        var filtered = await ApiJson.GetAsync<RequestSummaryDto>(client, Summary + "?status=Completed");
        Assert.Equal(await CountAsync(app, RequestStatus.Completed), filtered.Total);

        // A change through the API commits, then removes the entry: the next read is fresh.
        using var response = await StatusUpdateTests.PatchAsync(client, apiTarget.Id, new { newStatus = "Waiting", expectedVersion = apiTarget.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertMatchesDatabaseAsync(app, await ApiJson.GetAsync<RequestSummaryDto>(client, Summary));
    }

    [Fact]
    public async Task Change_on_one_instance_is_seen_by_another_instance_at_once()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        await using var instanceB = app.CreateInstance();
        using var clientA = app.CreateClient();
        using var clientB = app.CreateClient(instance: instanceB);
        var (sqlTarget, apiTarget) = TwoInProgress(app);

        // B fills the cache, A reads B's entry (proof that they share it, not a local copy).
        var cached = await ApiJson.GetAsync<RequestSummaryDto>(clientB, Summary);
        await CompleteWithSqlAsync(app, sqlTarget.Id);
        Assert.Equal(cached, await ApiJson.GetAsync<RequestSummaryDto>(clientA, Summary), SummaryComparer.Instance);
        Assert.Equal(cached, await ApiJson.GetAsync<RequestSummaryDto>(clientB, Summary), SummaryComparer.Instance);

        // A changes a status; B's very next read is fresh, without waiting for the expiry.
        using var response = await StatusUpdateTests.PatchAsync(clientA, apiTarget.Id, new { newStatus = "Waiting", expectedVersion = apiTarget.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertMatchesDatabaseAsync(app, await ApiJson.GetAsync<RequestSummaryDto>(clientB, Summary));
    }

    [Fact]
    public async Task Without_redis_the_summary_comes_from_the_database_and_changes_still_succeed()
    {
        await using var redis = new RedisBuilder("redis:8-alpine").Build();
        await redis.StartAsync(TestContext.Current.CancellationToken);
        await using var app = await WritableApp.CreateAsync(shared);
        await using var instance = app.CreateInstance(redis.GetConnectionString());
        using var client = app.CreateClient(instance: instance);
        var (sqlTarget, apiTarget) = TwoInProgress(app);
        await ApiJson.GetAsync<RequestSummaryDto>(client, Summary); // cached while Redis is up

        await redis.StopAsync(TestContext.Current.CancellationToken);
        await CompleteWithSqlAsync(app, sqlTarget.Id);

        var timer = Stopwatch.StartNew();
        await AssertMatchesDatabaseAsync(app, await ApiJson.GetAsync<RequestSummaryDto>(client, Summary));
        using var response = await StatusUpdateTests.PatchAsync(client, apiTarget.Id, new { newStatus = "Waiting", expectedVersion = apiTarget.Version });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await AssertMatchesDatabaseAsync(app, await ApiJson.GetAsync<RequestSummaryDto>(client, Summary));
        TestContext.Current.SendDiagnosticMessage($"Summary, change and summary without Redis took {timer.ElapsedMilliseconds} ms");

        // Ready stays 200 (Degraded) so the instance keeps serving; the failed removal is a warning (Q26).
        using var health = await client.GetAsync(new Uri("/health/ready", UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal("Degraded", await health.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Contains(instance.Logs.Entries, e =>
            e.StartsWith("Warning", StringComparison.Ordinal) && e.Contains("Could not remove the cached summary", StringComparison.Ordinal));
    }

    private static (Infrastructure.Persistence.RequestEntity Sql, Infrastructure.Persistence.RequestEntity Api) TwoInProgress(WritableApp app)
    {
        var inProgress = app.Data.Requests.Where(r => r.Status == RequestStatus.InProgress).Take(2).ToList();
        return (inProgress[0], inProgress[1]);
    }

    private static async Task CompleteWithSqlAsync(WritableApp app, int id)
    {
        await using var command = app.DataSource.CreateCommand(
            $"UPDATE requests SET status = {(short)RequestStatus.Completed}, version = version + 1 WHERE id = {id}");
        Assert.Equal(1, await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken));
    }

    private static Task<long> CountAsync(WritableApp app, RequestStatus status) =>
        app.ScalarAsync<long>($"SELECT count(*) FROM requests WHERE status = {(short)status}");

    private static async Task AssertMatchesDatabaseAsync(WritableApp app, RequestSummaryDto summary)
    {
        foreach (var status in Enum.GetValues<RequestStatus>())
        {
            Assert.Equal(await CountAsync(app, status), summary.ByStatus.Single(s => s.Status == status).Count);
        }
    }

    /// <summary>Records holding lists compare lists by reference; compare their contents.</summary>
    private sealed class SummaryComparer : IEqualityComparer<RequestSummaryDto>
    {
        public static readonly SummaryComparer Instance = new();

        public bool Equals(RequestSummaryDto? x, RequestSummaryDto? y) =>
            x is not null && y is not null && x.Total == y.Total &&
            x.ByStatus.SequenceEqual(y.ByStatus) && x.OpenByPriority.SequenceEqual(y.OpenByPriority) &&
            x.TopAssigneesByOpen.SequenceEqual(y.TopAssigneesByOpen);

        public int GetHashCode(RequestSummaryDto obj) => obj.Total;
    }
}
