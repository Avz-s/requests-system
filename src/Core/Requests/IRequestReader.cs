namespace RequestsSystem.Core.Requests;

/// <summary>
/// Read side, implemented in Infrastructure with EF Core. Exists because Core may not
/// reference EF Core (CLAUDE.md). All filtering, sorting and paging happen in the database.
/// </summary>
public interface IRequestReader
{
    Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken);

    /// <returns>null when the request does not exist.</returns>
    Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken);

    /// <returns>Changes in time order; null when the request does not exist.</returns>
    Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken);
}
