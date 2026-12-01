using Microsoft.EntityFrameworkCore;
using RequestsSystem.Core.Requests;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Infrastructure.Queries;

/// <summary>
/// IRequestReader on EF Core. Every query is built as IQueryable and executed once in
/// PostgreSQL: filter, count, sort, OFFSET/LIMIT and projection to DTOs. Only one page
/// of rows ever leaves the database. Read-only, so nothing is tracked.
/// </summary>
internal sealed class RequestReader(RequestsDbContext db) : IRequestReader
{
    public async Task<PagedResult<RequestDto>> ListAsync(RequestListCriteria criteria, CancellationToken cancellationToken)
    {
        var filtered = RequestQueryBuilder.ApplyFilters(db.Requests.AsNoTracking(), criteria);

        var total = await filtered.CountAsync(cancellationToken);
        var offset = (criteria.Page - 1) * criteria.PageSize;
        if (total == 0 || offset >= total)
        {
            return new PagedResult<RequestDto>([], criteria.Page, criteria.PageSize, total);
        }

        var items = await RequestQueryBuilder.ApplySort(filtered, criteria.SortBy, criteria.SortDir)
            .Skip(offset)
            .Take(criteria.PageSize)
            .Select(r => new RequestDto(r.Id, r.Title, r.OrganizationName, r.Status, r.Priority, r.AssignedTo, r.CreatedAt, r.UpdatedAt, r.Version))
            .ToListAsync(cancellationToken);

        return new PagedResult<RequestDto>(items, criteria.Page, criteria.PageSize, total);
    }

    public Task<RequestDto?> GetAsync(int id, CancellationToken cancellationToken) =>
        db.Requests.AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new RequestDto(r.Id, r.Title, r.OrganizationName, r.Status, r.Priority, r.AssignedTo, r.CreatedAt, r.UpdatedAt, r.Version))
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<StatusHistoryEntryDto>?> GetHistoryAsync(int id, CancellationToken cancellationToken)
    {
        var entries = await db.StatusHistory.AsNoTracking()
            .Where(h => h.RequestId == id)
            .OrderBy(h => h.ChangedAt).ThenBy(h => h.Id)
            .Select(h => new StatusHistoryEntryDto(h.Id, h.PreviousStatus, h.NewStatus, h.ChangedAt, h.ChangedBy))
            .ToListAsync(cancellationToken);

        // No history can mean "never changed" or "no such request"; only then check existence.
        if (entries.Count == 0 && !await db.Requests.AnyAsync(r => r.Id == id, cancellationToken))
        {
            return null;
        }

        return entries;
    }
}
