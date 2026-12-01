using System.Net;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Domain;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Api.IntegrationTests.Requests;

/// <summary>GET /api/requests/aggregations against the known dataset, unfiltered and filtered.</summary>
public sealed class AggregationsTests(TestAppFactory factory)
{
    [Fact]
    public async Task Unfiltered_summary_matches_the_data()
    {
        var summary = await GetAsync("");

        AssertMatches(factory.TestData.Requests, summary);
        Assert.Equal(TestAppFactory.TestDataCount, summary.Total);
    }

    [Fact]
    public async Task Json_uses_the_same_enum_names_and_order_as_the_rest_of_the_api()
    {
        using var client = factory.CreateClient();

        var body = await client.GetStringAsync(new Uri("/api/requests/aggregations", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Contains("\"byStatus\":[{\"status\":\"New\",\"count\":", body, StringComparison.Ordinal);
        Assert.Contains("{\"status\":\"InProgress\",\"count\":", body, StringComparison.Ordinal);
        Assert.Contains("\"openByPriority\":[{\"priority\":\"Low\",\"count\":", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Filters_apply_to_every_count()
    {
        var from = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var expected = factory.TestData.Requests
            .Where(r => r.Priority != RequestPriority.Low && r.CreatedAt >= from)
            .ToList();

        var summary = await GetAsync("priority=Medium&priority=High&dateFrom=2026-01-01");

        AssertMatches(expected, summary);
        Assert.Equal(0, summary.OpenByPriority.Single(p => p.Priority == RequestPriority.Low).Count);
    }

    [Fact]
    public async Task No_match_gives_zeros_for_every_status_and_priority()
    {
        var summary = await GetAsync("search=no-such-text-anywhere");

        Assert.Equal(0, summary.Total);
        Assert.Equal(Enum.GetValues<RequestStatus>(), summary.ByStatus.Select(s => s.Status));
        Assert.Equal(Enum.GetValues<RequestPriority>(), summary.OpenByPriority.Select(p => p.Priority));
        Assert.All(summary.ByStatus, s => Assert.Equal(0, s.Count));
        Assert.All(summary.OpenByPriority, p => Assert.Equal(0, p.Count));
        Assert.Empty(summary.TopAssigneesByOpen);
    }

    [Fact]
    public async Task Invalid_filter_returns_400()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/requests/aggregations?search=ab", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static void AssertMatches(IReadOnlyList<RequestEntity> rows, RequestSummaryDto summary)
    {
        Assert.Equal(rows.Count, summary.Total);
        Assert.Equal(
            Enum.GetValues<RequestStatus>().Select(s => (s, rows.Count(r => r.Status == s))),
            summary.ByStatus.Select(s => (s.Status, s.Count)));

        var open = rows.Where(r => r.Status != RequestStatus.Completed).ToList();
        Assert.Equal(
            Enum.GetValues<RequestPriority>().Select(p => (p, open.Count(r => r.Priority == p))),
            summary.OpenByPriority.Select(p => (p.Priority, p.Count)));

        // Compare counts, not names at a tie: the 10 largest counts, in order, and each name's own count.
        var openPerAssignee = open.Where(r => r.AssignedTo is not null)
            .GroupBy(r => r.AssignedTo!)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        Assert.Equal(openPerAssignee.Values.OrderDescending().Take(10), summary.TopAssigneesByOpen.Select(a => a.OpenCount));
        Assert.All(summary.TopAssigneesByOpen, a => Assert.Equal(openPerAssignee[a.AssignedTo], a.OpenCount));
    }

    private async Task<RequestSummaryDto> GetAsync(string query)
    {
        using var client = factory.CreateClient();
        return await ApiJson.GetAsync<RequestSummaryDto>(client, "/api/requests/aggregations?" + query);
    }
}
