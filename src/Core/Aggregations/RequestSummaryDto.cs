namespace RequestsSystem.Core.Aggregations;

/// <summary>
/// Dashboard numbers for the requests that match the filters (Q15). "Open" means not Completed.
/// ByStatus lists every status in workflow order and OpenByPriority every priority from Low
/// to High, with 0 when there are none. Lists (not dictionaries) keep the order and use the
/// same enum names as the rest of the API.
/// </summary>
public sealed record RequestSummaryDto(
    int Total,
    IReadOnlyList<StatusCountDto> ByStatus,
    IReadOnlyList<PriorityCountDto> OpenByPriority,
    IReadOnlyList<AssigneeCountDto> TopAssigneesByOpen);
