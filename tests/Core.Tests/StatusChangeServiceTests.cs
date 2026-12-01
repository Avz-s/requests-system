using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.Tests;

/// <summary>Order of checks and outcomes of the shared status change logic, with in-memory fakes.</summary>
public sealed class StatusChangeServiceTests
{
    private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero).AddTicks(1234567);
    private static readonly RequestDto InProgressV3 = new(
        7, "Title", "Org", RequestStatus.InProgress, RequestPriority.High, "Dana",
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), 3);

    [Fact]
    public async Task Allowed_change_is_written_and_returns_the_updated_request()
    {
        var store = new FakeStore { Result = 4 };
        var service = Service(InProgressV3, store);

        var outcome = await service.ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Updated, outcome.Kind);
        Assert.Equal(RequestStatus.Waiting, outcome.Request!.Status);
        Assert.Equal(4, outcome.Request.Version);
        Assert.Equal(0, outcome.Request.UpdatedAt.Ticks % 10); // microsecond precision, like PostgreSQL
        Assert.Equal((7, 3, RequestStatus.InProgress, RequestStatus.Waiting, "Dana"), store.LastCall);
    }

    [Fact]
    public async Task Missing_request_is_NotFound_and_nothing_is_written()
    {
        var store = new FakeStore();

        var outcome = await Service(null, store).ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.NotFound, outcome.Kind);
        Assert.Null(store.LastCall);
    }

    [Fact]
    public async Task Stale_version_is_a_Conflict_before_the_transition_is_checked()
    {
        var store = new FakeStore();

        // Completed is allowed from InProgress, New is not; the version check comes first either way.
        var outcome = await Service(InProgressV3, store).ChangeStatusAsync(Command(RequestStatus.New, 2), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Conflict, outcome.Kind);
        Assert.Equal(3, outcome.Request!.Version);
        Assert.Null(store.LastCall);
    }

    [Theory]
    [InlineData(RequestStatus.New)]
    [InlineData(RequestStatus.InProgress)]
    public async Task Disallowed_or_same_status_is_InvalidTransition(RequestStatus target)
    {
        var store = new FakeStore();

        var outcome = await Service(InProgressV3, store).ChangeStatusAsync(Command(target, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.InvalidTransition, outcome.Kind);
        Assert.Equal([RequestStatus.Waiting, RequestStatus.Completed], outcome.AllowedTargets);
        Assert.Null(store.LastCall);
    }

    [Fact]
    public async Task Losing_the_race_in_the_database_is_a_Conflict()
    {
        var store = new FakeStore { Result = null };

        var outcome = await Service(InProgressV3, store).ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Conflict, outcome.Kind);
        Assert.NotNull(store.LastCall);
    }

    public static TheoryData<ChangeStatusCommand, string> InvalidCommands() => new()
    {
        { new ChangeStatusCommand(7, null, 3, "Dana"), "newStatus" },
        { new ChangeStatusCommand(7, (RequestStatus)9, 3, "Dana"), "newStatus" },
        { new ChangeStatusCommand(7, RequestStatus.Waiting, null, "Dana"), "expectedVersion" },
        { new ChangeStatusCommand(7, RequestStatus.Waiting, 0, "Dana"), "expectedVersion" },
        { new ChangeStatusCommand(7, RequestStatus.Waiting, 3, " "), "changedBy" },
        { new ChangeStatusCommand(7, RequestStatus.Waiting, 3, new string('a', 101)), "changedBy" },
    };

    [Theory]
    [MemberData(nameof(InvalidCommands))]
    public async Task Invalid_command_is_rejected_before_any_read(ChangeStatusCommand command, string field)
    {
        var reader = new FakeReader(InProgressV3);
        var service = new StatusChangeService(reader, new FakeStore(), new FixedTime());

        var error = await Assert.ThrowsAsync<ValidationException>(() => service.ChangeStatusAsync(command, CancellationToken.None));

        Assert.True(error.Errors.ContainsKey(field));
        Assert.Equal(0, reader.Reads);
    }

    private static ChangeStatusCommand Command(RequestStatus newStatus, int expectedVersion) =>
        new(7, newStatus, expectedVersion, "Dana");

    private static StatusChangeService Service(RequestDto? current, FakeStore store) =>
        new(new FakeReader(current), store, new FixedTime());

    private sealed class FixedTime : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeStore : IRequestStatusStore
    {
        public int? Result { get; init; }

        public (int, int, RequestStatus, RequestStatus, string)? LastCall { get; private set; }

        public Task<int?> TryApplyAsync(
            int requestId, int expectedVersion, RequestStatus previousStatus, RequestStatus newStatus,
            string changedBy, DateTimeOffset changedAt, CancellationToken cancellationToken)
        {
            LastCall = (requestId, expectedVersion, previousStatus, newStatus, changedBy);
            return Task.FromResult(Result);
        }
    }

    private sealed class FakeReader(RequestDto? current) : IRequestReader
    {
        public int Reads { get; private set; }

        public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken)
        {
            Reads++;
            return Task.FromResult(current);
        }

        public Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<RequestSummaryDto> GetSummaryAsync(RequestListCriteria criteria, int topAssignees, CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

        public Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
    }
}
