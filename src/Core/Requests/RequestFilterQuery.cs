using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Requests;

/// <summary>
/// Raw filter and search parameters as they arrive in the query string, shared by the
/// list and the aggregations. Nothing here is trusted; <see cref="RequestListQueryValidator"/>
/// turns it into <see cref="RequestListCriteria"/>. Property names are the query parameter
/// names (status and priority may repeat).
/// </summary>
public class RequestFilterQuery
{
    public IReadOnlyList<RequestStatus>? Status { get; set; }

    public IReadOnlyList<RequestPriority>? Priority { get; set; }

    /// <summary>Exact handler name.</summary>
    public string? AssignedTo { get; set; }

    /// <summary>true: only requests without a handler. Cannot be combined with assignedTo.</summary>
    public bool? Unassigned { get; set; }

    /// <summary>Exact organization name.</summary>
    public string? OrganizationName { get; set; }

    public RequestDateField? DateField { get; set; }

    /// <summary>ISO 8601 instant, inclusive. Without an offset it is read as UTC.</summary>
    public string? DateFrom { get; set; }

    /// <summary>ISO 8601 instant, exclusive. Without an offset it is read as UTC.</summary>
    public string? DateTo { get; set; }

    /// <summary>Case-insensitive substring of title or organization name; 3–100 characters.</summary>
    public string? Search { get; set; }
}
