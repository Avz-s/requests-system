using RequestsSystem.Core.Aggregations;

namespace RequestsSystem.Core.Requests;

/// <summary>
/// Read side, implemented in Infrastructure with EF Core. Exists because Core may not
/// reference EF Core (CLAUDE.md). All filtering, sorting, paging and counting happen in the database.
/// </summary>
public interface IRequestReader
{
    Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken);

    /// <returns>null when the request does not exist.</returns>
    Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken);

    /// <returns>Changes in time order; null when the request does not exist.</returns>
    Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken);

    /// <summary>Counts for the requests matching the criteria; sorting and paging are ignored.</summary>
    Task<RequestSummaryDto> GetSummaryAsync(RequestListCriteria criteria, int topAssignees, CancellationToken cancellationToken);

    /// <summary>Distinct handler names, sorted.</summary>
    Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken);

    /// <summary>Distinct organization names, sorted.</summary>
    Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken);
}
