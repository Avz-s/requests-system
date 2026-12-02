using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging.Abstractions;
using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Core.Tests.Fakes;

namespace RequestsSystem.Core.Tests;

/// <summary>
/// What is cached and when it is removed (Q15, Q17a, CLAUDE.md "invalidate only after a
/// successful commit"). Redis behaviour itself is covered by the integration tests.
/// </summary>
public sealed class SummaryCacheRulesTests
{
    private static readonly RequestDto InProgress = StatusChangeServiceTests.InProgressV3 with { Id = 1 };
    private static readonly RequestDto InProgress2 = InProgress with { Id = 2 };
    private static readonly RequestDto Completed = InProgress with { Id = 3, Status = RequestStatus.Completed };

    private readonly FakeHybridCache _cache = new();

    [Fact]
    public async Task Unfiltered_summary_is_loaded_once_and_kept_in_the_shared_cache_only()
    {
        var reader = new FakeRequestReader();
        var queries = new RequestQueryService(reader, new SummaryCache(_cache, NullLogger<SummaryCache>.Instance), new LookupCache(_cache));

        await queries.GetSummaryAsync(new RequestFilterQuery(), CancellationToken.None);
        await queries.GetSummaryAsync(new RequestFilterQuery { Search = "  " }, CancellationToken.None); // blank = no filter

        Assert.Single(reader.SummaryLoads);
        Assert.Equal(TimeSpan.FromSeconds(60), _cache.LastOptions!.Expiration);
        Assert.Equal(HybridCacheEntryFlags.DisableLocalCache, _cache.LastOptions.Flags);
    }

    public static TheoryData<RequestFilterQuery> FilteredQueries() => new()
    {
        new RequestFilterQuery { Status = [RequestStatus.New] },
        new RequestFilterQuery { Priority = [RequestPriority.High] },
        new RequestFilterQuery { AssignedTo = "Dana" },
        new RequestFilterQuery { Unassigned = true },
        new RequestFilterQuery { OrganizationName = "Org" },
        new RequestFilterQuery { DateFrom = "2026-01-01" },
        new RequestFilterQuery { DateTo = "2026-01-01" },
        new RequestFilterQuery { Search = "abc" },
    };

    [Theory]
    [MemberData(nameof(FilteredQueries))]
    public async Task Filtered_summary_always_comes_from_the_reader(RequestFilterQuery query)
    {
        var reader = new FakeRequestReader();
        var queries = new RequestQueryService(reader, new SummaryCache(_cache, NullLogger<SummaryCache>.Instance), new LookupCache(_cache));

        await queries.GetSummaryAsync(query, CancellationToken.None);
        await queries.GetSummaryAsync(query, CancellationToken.None);

        Assert.Equal(2, reader.SummaryLoads.Count);
        Assert.Null(_cache.LastOptions);
    }

    [Fact]
    public async Task Successful_single_change_removes_the_summary_once()
    {
        var service = Service(new FakeStatusStore());

        await service.ChangeStatusAsync(new ChangeStatusCommand(1, RequestStatus.Waiting, 3, "Dana"), CancellationToken.None);

        Assert.Equal([SummaryCache.Key], _cache.Removed);
    }

    [Theory]
    [InlineData(99, RequestStatus.Waiting, 3)] // NotFound
    [InlineData(1, RequestStatus.Waiting, 2)] // Conflict (stale)
    [InlineData(2, RequestStatus.Waiting, 3)] // Conflict (lost the race in the database)
    [InlineData(3, RequestStatus.Waiting, 3)] // InvalidTransition
    public async Task Single_change_that_writes_nothing_keeps_the_summary(int id, RequestStatus status, int version)
    {
        var service = Service(new FakeStatusStore { LoseRaceFor = { 2 } });

        await service.ChangeStatusAsync(new ChangeStatusCommand(id, status, version, "Dana"), CancellationToken.None);

        Assert.Empty(_cache.Removed);
    }

    [Fact]
    public async Task Bulk_removes_the_summary_once_however_many_items_changed()
    {
        var service = Service(new FakeStatusStore());

        var result = await service.ChangeStatusBulkAsync(
            new BulkStatusRequest(RequestStatus.Waiting, [new(1, 3), new(2, 3), new(3, 3)]), "Dana", CancellationToken.None);

        Assert.Equal(2, result.Updated);
        Assert.Equal([SummaryCache.Key], _cache.Removed);
    }

    [Fact]
    public async Task Bulk_with_no_change_keeps_the_summary()
    {
        var service = Service(new FakeStatusStore());

        await service.ChangeStatusBulkAsync(new BulkStatusRequest(RequestStatus.Waiting, [new(3, 3), new(99, 1)]), "Dana", CancellationToken.None);

        Assert.Empty(_cache.Removed);
    }

    [Fact]
    public async Task Bulk_cancelled_after_a_commit_still_removes_the_summary()
    {
        using var cancellation = new CancellationTokenSource();
        var service = Service(new FakeStatusStore { AfterCommit = cancellation.Cancel });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ChangeStatusBulkAsync(
            new BulkStatusRequest(RequestStatus.Waiting, [new(1, 3), new(2, 3)]), "Dana", cancellation.Token));

        Assert.Equal([SummaryCache.Key], _cache.Removed);
    }

    [Fact]
    public async Task Failed_removal_does_not_fail_the_committed_change()
    {
        var reader = new FakeRequestReader(InProgress);
        var cache = new SummaryCache(new FakeHybridCache { FailRemove = true }, NullLogger<SummaryCache>.Instance);
        var service = new StatusChangeService(reader, new FakeStatusStore(), cache, new FixedTime());

        var outcome = await service.ChangeStatusAsync(new ChangeStatusCommand(1, RequestStatus.Waiting, 3, "Dana"), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Updated, outcome.Kind);
    }

    private StatusChangeService Service(FakeStatusStore store) =>
        new(new FakeRequestReader(InProgress, InProgress2, Completed), store, new SummaryCache(_cache, NullLogger<SummaryCache>.Instance), new FixedTime());
}
