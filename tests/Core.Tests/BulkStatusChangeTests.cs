using Microsoft.Extensions.Logging.Abstractions;
using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Core.Tests.Fakes;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.Tests;

/// <summary>Bulk status change (Q03): validation of the whole body, then the single-change logic per item.</summary>
public sealed class BulkStatusChangeTests
{
    private static readonly RequestDto InProgress = StatusChangeServiceTests.InProgressV3 with { Id = 1 };
    private static readonly RequestDto InProgressToLose = InProgress with { Id = 2 };
    private static readonly RequestDto Completed = InProgress with { Id = 3, Status = RequestStatus.Completed };
    private static readonly RequestDto Stale = InProgress with { Id = 4, Version = 9 };

    [Fact]
    public async Task Each_item_gets_its_own_outcome_in_the_order_sent_and_only_allowed_ones_are_written()
    {
        var store = new FakeStatusStore { LoseRaceFor = { 2 } };
        var service = new StatusChangeService(new FakeRequestReader(InProgress, InProgressToLose, Completed, Stale), store, new SummaryCache(new FakeHybridCache(), NullLogger<SummaryCache>.Instance), new FixedTime());
        var request = new BulkStatusRequest(RequestStatus.Waiting,
        [
            new(3, 3), // Completed is final
            new(1, 3),
            new(99, 1), // missing
            new(4, 3), // stale: current version is 9
            new(2, 3), // loses the race in the database
        ]);

        var result = await service.ChangeStatusBulkAsync(request, "Dana", CancellationToken.None);

        Assert.Equal([3, 1, 99, 4, 2], result.Items.Select(i => i.RequestId));
        Assert.Equal(
            [StatusChangeOutcomeKind.InvalidTransition, StatusChangeOutcomeKind.Updated, StatusChangeOutcomeKind.NotFound,
             StatusChangeOutcomeKind.Conflict, StatusChangeOutcomeKind.Conflict],
            result.Items.Select(i => i.Kind));
        Assert.Equal((5, 1, 1, 2, 1), (result.Total, result.Updated, result.NotFound, result.Conflicts, result.InvalidTransitions));
        Assert.Equal(4, result.Items[1].Request!.Version);
        Assert.Equal(9, result.Items[3].Request!.Version);

        // Only the two that passed every check reached the database, both with the bulk caller's name.
        Assert.Equal([(1, 3), (2, 3)], store.Calls.Select(c => (c.RequestId, c.ExpectedVersion)));
        Assert.All(store.Calls, c => Assert.Equal((RequestStatus.Waiting, "Dana"), (c.New, c.ChangedBy)));
    }

    public static TheoryData<BulkStatusRequest, string, string> InvalidRequests() => new()
    {
        { new(null, [new(1, 3)]), "Dana", "newStatus" },
        { new((RequestStatus)9, [new(1, 3)]), "Dana", "newStatus" },
        { new(RequestStatus.Waiting, null), "Dana", "items" },
        { new(RequestStatus.Waiting, []), "Dana", "items" },
        { new(RequestStatus.Waiting, Enumerable.Range(1, 101).Select(i => new BulkStatusItem(i, 1)).ToList()), "Dana", "items" },
        { new(RequestStatus.Waiting, [new(1, 3), new(2, 1), new(1, 3)]), "Dana", "items" },
        { new(RequestStatus.Waiting, [new(1, 3), null]), "Dana", "items[1]" },
        { new(RequestStatus.Waiting, [new(null, 3)]), "Dana", "items[0].id" },
        { new(RequestStatus.Waiting, [new(0, 3)]), "Dana", "items[0].id" },
        { new(RequestStatus.Waiting, [new(1, 3), new(2, null)]), "Dana", "items[1].expectedVersion" },
        { new(RequestStatus.Waiting, [new(1, 0)]), "Dana", "items[0].expectedVersion" },
        { new(RequestStatus.Waiting, [new(1, 3)]), " ", "changedBy" },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Invalid_body_is_rejected_before_anything_is_read_or_written(BulkStatusRequest request, string changedBy, string field)
    {
        var reader = new FakeRequestReader(InProgress);
        var store = new FakeStatusStore();
        var service = new StatusChangeService(reader, store, new SummaryCache(new FakeHybridCache(), NullLogger<SummaryCache>.Instance), new FixedTime());

        var error = await Assert.ThrowsAsync<ValidationException>(() => service.ChangeStatusBulkAsync(request, changedBy, CancellationToken.None));

        Assert.True(error.Errors.ContainsKey(field), string.Join(", ", error.Errors.Keys));
        Assert.Equal(0, reader.Reads);
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task Exactly_one_hundred_items_are_accepted()
    {
        var service = new StatusChangeService(new FakeRequestReader(), new FakeStatusStore(), new SummaryCache(new FakeHybridCache(), NullLogger<SummaryCache>.Instance), new FixedTime());
        var items = Enumerable.Range(1, StatusChangeService.MaxBulkItems).Select(i => new BulkStatusItem(i, 1)).ToList();

        var result = await service.ChangeStatusBulkAsync(new(RequestStatus.Waiting, items), "Dana", CancellationToken.None);

        Assert.Equal((100, 100), (result.Total, result.NotFound));
    }
}
