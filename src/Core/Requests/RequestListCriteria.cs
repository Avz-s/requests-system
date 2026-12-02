using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Requests;

/// <summary>
/// Validated, normalized list parameters. The only input the database query accepts.
/// Empty status/priority lists mean "any".
/// </summary>
public sealed record RequestListCriteria
{
    public IReadOnlyList<RequestStatus> Statuses { get; init; } = [];

    public IReadOnlyList<RequestPriority> Priorities { get; init; } = [];

    public string? AssignedTo { get; init; }

    public bool OnlyUnassigned { get; init; }

    public string? OrganizationName { get; init; }

    public RequestDateField DateField { get; init; } = RequestDateField.CreatedAt;

    public DateTimeOffset? DateFrom { get; init; }

    public DateTimeOffset? DateTo { get; init; }

    public string? Search { get; init; }

    public RequestSortField SortBy { get; init; } = RequestSortField.CreatedAt;

    public SortDirection SortDir { get; init; } = SortDirection.Desc;

    public int Page { get; init; } = 1;

    public int PageSize { get; init; } = RequestListQueryValidator.DefaultPageSize;

    /// <summary>True when no filter or search narrows the rows (sorting and paging do not count).</summary>
    public bool HasNoFilters =>
        Statuses.Count == 0 && Priorities.Count == 0 && AssignedTo is null && !OnlyUnassigned &&
        OrganizationName is null && DateFrom is null && DateTo is null && Search is null;
}
