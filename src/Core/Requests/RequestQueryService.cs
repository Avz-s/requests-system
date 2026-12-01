using RequestsSystem.Core.Aggregations;

namespace RequestsSystem.Core.Requests;

/// <summary>Read use cases: validate input, then ask the reader. Keeps rules out of controllers.</summary>
public sealed class RequestQueryService(IRequestReader reader)
{
    public const int TopAssignees = 10;

    public Task<PagedResult<RequestDto>> ListAsync(RequestListQuery query, CancellationToken cancellationToken) =>
        reader.ListAsync(RequestListQueryValidator.Validate(query), cancellationToken);

    public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken) =>
        reader.GetHistoryAsync(id, cancellationToken);

    public Task<RequestSummaryDto> GetSummaryAsync(RequestFilterQuery query, CancellationToken cancellationToken) =>
        reader.GetSummaryAsync(RequestListQueryValidator.ValidateFilters(query), TopAssignees, cancellationToken);

    public Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken) =>
        reader.GetAssigneesAsync(cancellationToken);

    public Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken) =>
        reader.GetOrganizationsAsync(cancellationToken);
}
