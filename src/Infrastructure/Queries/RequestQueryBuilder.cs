using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RequestsSystem.Core.Requests;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Infrastructure.Queries;

/// <summary>
/// Turns criteria into SQL. Shared by the list and (T7) the aggregations so both
/// always apply the same filters. Nothing here runs until the query is executed.
/// </summary>
internal static class RequestQueryBuilder
{
    private const string LikeEscape = "\\";

    public static IQueryable<RequestEntity> ApplyFilters(IQueryable<RequestEntity> query, RequestListCriteria criteria)
    {
        if (criteria.Statuses.Count > 0)
        {
            query = query.Where(r => criteria.Statuses.Contains(r.Status));
        }

        if (criteria.Priorities.Count > 0)
        {
            query = query.Where(r => criteria.Priorities.Contains(r.Priority));
        }

        if (criteria.OnlyUnassigned)
        {
            query = query.Where(r => r.AssignedTo == null);
        }
        else if (criteria.AssignedTo is { } assignedTo)
        {
            query = query.Where(r => r.AssignedTo == assignedTo);
        }

        if (criteria.OrganizationName is { } organizationName)
        {
            query = query.Where(r => r.OrganizationName == organizationName);
        }

        // Date range: from is inclusive, to is exclusive (Q11a).
        var byUpdatedAt = criteria.DateField == RequestDateField.UpdatedAt;
        if (criteria.DateFrom is { } from)
        {
            query = byUpdatedAt ? query.Where(r => r.UpdatedAt >= from) : query.Where(r => r.CreatedAt >= from);
        }

        if (criteria.DateTo is { } to)
        {
            query = byUpdatedAt ? query.Where(r => r.UpdatedAt < to) : query.Where(r => r.CreatedAt < to);
        }

        if (criteria.Search is { } search)
        {
            // Substring match on either column (Q12); wildcards typed by the user are literal.
            var pattern = "%" + EscapeLike(search) + "%";
            query = query.Where(r =>
                EF.Functions.ILike(r.Title, pattern, LikeEscape) ||
                EF.Functions.ILike(r.OrganizationName, pattern, LikeEscape));
        }

        return query;
    }

    /// <summary>Sort by the chosen field, then by id in the same direction, so every page is stable.</summary>
    public static IQueryable<RequestEntity> ApplySort(IQueryable<RequestEntity> query, RequestSortField sortBy, SortDirection direction)
    {
        var descending = direction == SortDirection.Desc;
        return sortBy switch
        {
            RequestSortField.UpdatedAt => Order(query, r => r.UpdatedAt, descending),
            RequestSortField.Priority => Order(query, r => r.Priority, descending),
            RequestSortField.Status => Order(query, r => r.Status, descending),
            RequestSortField.Title => Order(query, r => r.Title, descending),
            _ => Order(query, r => r.CreatedAt, descending),
        };
    }

    /// <summary>Makes %, _ and \ match literally in a LIKE pattern.</summary>
    internal static string EscapeLike(string value) =>
        value.Replace(LikeEscape, LikeEscape + LikeEscape, StringComparison.Ordinal)
            .Replace("%", LikeEscape + "%", StringComparison.Ordinal)
            .Replace("_", LikeEscape + "_", StringComparison.Ordinal);

    private static IOrderedQueryable<RequestEntity> Order<TKey>(
        IQueryable<RequestEntity> query,
        Expression<Func<RequestEntity, TKey>> key,
        bool descending) =>
        descending
            ? query.OrderByDescending(key).ThenByDescending(r => r.Id)
            : query.OrderBy(key).ThenBy(r => r.Id);
}
