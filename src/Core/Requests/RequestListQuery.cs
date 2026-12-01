namespace RequestsSystem.Core.Requests;

/// <summary>Raw list parameters: the shared filters plus sorting and paging.</summary>
public sealed class RequestListQuery : RequestFilterQuery
{
    public RequestSortField? SortBy { get; set; }

    public SortDirection? SortDir { get; set; }

    public int? Page { get; set; }

    public int? PageSize { get; set; }
}
