using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Caching;

namespace RequestsSystem.Core.Requests;

/// <summary>Read use cases: validate input, then ask the reader. Keeps rules out of controllers.</summary>
public sealed class RequestQueryService(IRequestReader reader, SummaryCache summaryCache, LookupCache lookupCache)
{
    public const int TopAssignees = 10;

    public Task<PagedResult<RequestDto>> ListAsync(RequestListQuery query, CancellationToken cancellationToken) =>
        reader.ListAsync(RequestListQueryValidator.Validate(query), cancellationToken);

    public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken) =>
        reader.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken) =>
        reader.GetHistoryAsync(id, cancellationToken);

    /// <summary>Only the unfiltered summary is cached (Q15); filtered ones always come from the database.</summary>
    public async Task<RequestSummaryDto> GetSummaryAsync(RequestFilterQuery query, CancellationToken cancellationToken)
    {
        var criteria = RequestListQueryValidator.ValidateFilters(query);
        if (!criteria.HasNoFilters)
        {
            return await reader.GetSummaryAsync(criteria, TopAssignees, cancellationToken);
        }

        return await summaryCache.GetOrCreateAsync(
            async ct => await reader.GetSummaryAsync(criteria, TopAssignees, ct), cancellationToken);
    }

    /// <summary>Cached (Q29): a full scan each time, for a list that does not change.</summary>
    public async Task<IReadOnlyList<string>> GetAssigneesAsync(CancellationToken cancellationToken) =>
        await lookupCache.GetOrCreateAsync(
            LookupCache.AssigneesKey, async ct => await reader.GetAssigneesAsync(ct), cancellationToken);

    /// <summary>Cached (Q29), like <see cref="GetAssigneesAsync"/>.</summary>
    public async Task<IReadOnlyList<string>> GetOrganizationsAsync(CancellationToken cancellationToken) =>
        await lookupCache.GetOrCreateAsync(
            LookupCache.OrganizationsKey, async ct => await reader.GetOrganizationsAsync(ct), cancellationToken);
}
