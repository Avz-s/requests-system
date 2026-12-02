using RequestsSystem.Core.Domain;
using RequestsSystem.Core.StatusChanges;

namespace RequestsSystem.Core.Tests.Fakes;

/// <summary>Records each write; succeeds with expectedVersion + 1 unless the id is set to lose the race.</summary>
internal sealed class FakeStatusStore : IRequestStatusStore
{
    public HashSet<int> LoseRaceFor { get; } = [];

    public List<(int RequestId, int ExpectedVersion, RequestStatus Previous, RequestStatus New, string ChangedBy)> Calls { get; } = [];

    public Task<int?> TryApplyAsync(
        int requestId, int expectedVersion, RequestStatus previousStatus, RequestStatus newStatus,
        string changedBy, DateTimeOffset changedAt, CancellationToken cancellationToken)
    {
        Calls.Add((requestId, expectedVersion, previousStatus, newStatus, changedBy));
        return Task.FromResult(LoseRaceFor.Contains(requestId) ? null : (int?)(expectedVersion + 1));
    }
}
