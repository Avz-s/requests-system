using System.Collections.Frozen;

namespace RequestsSystem.Core.Domain;

/// <summary>
/// Allowed status transitions (decision Q02). Moving to the same status is not a transition.
/// New → InProgress; InProgress → Waiting or Completed; Waiting → InProgress; Completed is final.
/// </summary>
public static class StatusTransitions
{
    private static readonly FrozenDictionary<RequestStatus, RequestStatus[]> Allowed =
        new Dictionary<RequestStatus, RequestStatus[]>
        {
            [RequestStatus.New] = [RequestStatus.InProgress],
            [RequestStatus.InProgress] = [RequestStatus.Waiting, RequestStatus.Completed],
            [RequestStatus.Waiting] = [RequestStatus.InProgress],
            [RequestStatus.Completed] = [],
        }.ToFrozenDictionary();

    public static bool IsAllowed(RequestStatus from, RequestStatus to) =>
        Allowed.TryGetValue(from, out var targets) && targets.Contains(to);

    /// <summary>Statuses the request may move to next; empty for a final status.</summary>
    public static IReadOnlyList<RequestStatus> AllowedTargets(RequestStatus from) =>
        Allowed.TryGetValue(from, out var targets) ? targets : [];
}
