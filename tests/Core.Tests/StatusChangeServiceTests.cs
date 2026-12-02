using Microsoft.Extensions.Logging.Abstractions;
using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Core.Tests.Fakes;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.Tests;

/// <summary>Order of checks and outcomes of the shared status change logic, with in-memory fakes.</summary>
public sealed class StatusChangeServiceTests
{
    internal static readonly RequestDto InProgressV3 = new(
        7, "Title", "Org", RequestStatus.InProgress, RequestPriority.High, "Dana",
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero), 3);

    [Fact]
    public async Task Allowed_change_is_written_and_returns_the_updated_request()
    {
        var store = new FakeStatusStore();
        var service = Service(store, InProgressV3);

        var outcome = await service.ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Updated, outcome.Kind);
        Assert.Equal(RequestStatus.Waiting, outcome.Request!.Status);
        Assert.Equal(4, outcome.Request.Version);
        Assert.Equal(0, outcome.Request.UpdatedAt.Ticks % 10); // microsecond precision, like PostgreSQL
        Assert.Equal((7, 3, RequestStatus.InProgress, RequestStatus.Waiting, "Dana"), Assert.Single(store.Calls));
    }

    [Fact]
    public async Task Missing_request_is_NotFound_and_nothing_is_written()
    {
        var store = new FakeStatusStore();

        var outcome = await Service(store).ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.NotFound, outcome.Kind);
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task Stale_version_is_a_Conflict_before_the_transition_is_checked()
    {
        var store = new FakeStatusStore();

        // Completed is allowed from InProgress, New is not; the version check comes first either way.
        var outcome = await Service(store, InProgressV3).ChangeStatusAsync(Command(RequestStatus.New, 2), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Conflict, outcome.Kind);
        Assert.Equal(3, outcome.Request!.Version);
        Assert.Empty(store.Calls);
    }

    [Theory]
    [InlineData(RequestStatus.New)]
    [InlineData(RequestStatus.InProgress)]
    public async Task Disallowed_or_same_status_is_InvalidTransition(RequestStatus target)
    {
        var store = new FakeStatusStore();

        var outcome = await Service(store, InProgressV3).ChangeStatusAsync(Command(target, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.InvalidTransition, outcome.Kind);
        Assert.Equal([RequestStatus.Waiting, RequestStatus.Completed], outcome.AllowedTargets);
        Assert.Empty(store.Calls);
    }

    [Fact]
    public async Task Losing_the_race_in_the_database_is_a_Conflict()
    {
        var store = new FakeStatusStore { LoseRaceFor = { 7 } };

        var outcome = await Service(store, InProgressV3).ChangeStatusAsync(Command(RequestStatus.Waiting, 3), CancellationToken.None);

        Assert.Equal(StatusChangeOutcomeKind.Conflict, outcome.Kind);
        Assert.Single(store.Calls);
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
        var reader = new FakeRequestReader(InProgressV3);
        var service = new StatusChangeService(reader, new FakeStatusStore(), new SummaryCache(new FakeHybridCache(), NullLogger<SummaryCache>.Instance), new FixedTime());

        var error = await Assert.ThrowsAsync<ValidationException>(() => service.ChangeStatusAsync(command, CancellationToken.None));

        Assert.True(error.Errors.ContainsKey(field));
        Assert.Equal(0, reader.Reads);
    }

    private static ChangeStatusCommand Command(RequestStatus newStatus, int expectedVersion) =>
        new(7, newStatus, expectedVersion, "Dana");

    private static StatusChangeService Service(FakeStatusStore store, params RequestDto[] requests) =>
        new(new FakeRequestReader(requests), store, new SummaryCache(new FakeHybridCache(), NullLogger<SummaryCache>.Instance), new FixedTime());
}
