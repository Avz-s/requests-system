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
}
