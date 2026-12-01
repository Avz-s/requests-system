using System.Globalization;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.Requests;

/// <summary>
/// All list and filter parameter rules in one place (Q11–Q14). Invalid input is rejected
/// with 400, never clamped. Error keys are the query parameter names; messages never echo
/// values. The list and the aggregations share the filter rules.
/// </summary>
public static class RequestListQueryValidator
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 100;
    public const int MaxPage = 1_000_000;
    public const int SearchMinLength = 3;
    public const int SearchMaxLength = 100;
    public const int AssignedToMaxLength = 100;
    public const int OrganizationNameMaxLength = 200;

    /// <summary>Filters, sorting and paging (GET /api/requests).</summary>
    public static RequestListCriteria Validate(RequestListQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var criteria = BuildFilters(query, errors);

        if (query.SortBy is { } sortBy && !Enum.IsDefined(sortBy))
        {
            errors["sortBy"] = ["Must be createdAt, updatedAt, priority, status or title."];
        }

        if (query.SortDir is { } sortDir && !Enum.IsDefined(sortDir))
        {
            errors["sortDir"] = ["Must be asc or desc."];
        }

        if (query.Page is < 1 or > MaxPage)
        {
            errors["page"] = [$"Must be between 1 and {MaxPage}."];
        }

        if (query.PageSize is < 1 or > MaxPageSize)
        {
            errors["pageSize"] = [$"Must be between 1 and {MaxPageSize}."];
        }

        ThrowIfAny(errors);
        return criteria with
        {
            SortBy = query.SortBy ?? RequestSortField.CreatedAt,
            SortDir = query.SortDir ?? SortDirection.Desc,
            Page = query.Page ?? 1,
            PageSize = query.PageSize ?? DefaultPageSize,
        };
    }

    /// <summary>Filters only (GET /api/requests/aggregations); sorting and paging keep their defaults.</summary>
    public static RequestListCriteria ValidateFilters(RequestFilterQuery query)
    {
        ArgumentNullException.ThrowIfNull(query);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var criteria = BuildFilters(query, errors);
        ThrowIfAny(errors);
        return criteria;
    }

    private static RequestListCriteria BuildFilters(RequestFilterQuery query, Dictionary<string, string[]> errors)
    {
        void Fail(string field, string message) => errors[field] = [message];

        var statuses = query.Status ?? [];
        if (statuses.Any(s => !Enum.IsDefined(s)))
        {
            Fail("status", "Unknown status.");
        }

        var priorities = query.Priority ?? [];
        if (priorities.Any(p => !Enum.IsDefined(p)))
        {
            Fail("priority", "Unknown priority.");
        }

        var assignedTo = Normalize(query.AssignedTo);
        if (assignedTo?.Length > AssignedToMaxLength)
        {
            Fail("assignedTo", $"Must be at most {AssignedToMaxLength} characters.");
        }

        var onlyUnassigned = query.Unassigned == true;
        if (onlyUnassigned && assignedTo is not null)
        {
            Fail("unassigned", "Cannot be combined with assignedTo.");
        }

        var organizationName = Normalize(query.OrganizationName);
        if (organizationName?.Length > OrganizationNameMaxLength)
        {
            Fail("organizationName", $"Must be at most {OrganizationNameMaxLength} characters.");
        }

        if (query.DateField is { } dateField && !Enum.IsDefined(dateField))
        {
            Fail("dateField", "Must be createdAt or updatedAt.");
        }

        var dateFrom = ParseInstant(query.DateFrom, "dateFrom", Fail);
        var dateTo = ParseInstant(query.DateTo, "dateTo", Fail);
        if (dateFrom is not null && dateTo is not null && dateFrom >= dateTo)
        {
            Fail("dateTo", "Must be later than dateFrom.");
        }

        var search = Normalize(query.Search);
        if (search is not null && (search.Length < SearchMinLength || search.Length > SearchMaxLength))
        {
            Fail("search", $"Must be {SearchMinLength} to {SearchMaxLength} characters.");
        }

        return new RequestListCriteria
        {
            Statuses = statuses.Distinct().ToArray(),
            Priorities = priorities.Distinct().ToArray(),
            AssignedTo = assignedTo,
            OnlyUnassigned = onlyUnassigned,
            OrganizationName = organizationName,
            DateField = query.DateField ?? RequestDateField.CreatedAt,
            DateFrom = dateFrom,
            DateTo = dateTo,
            Search = search,
        };
    }

    private static void ThrowIfAny(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    /// <summary>Trimmed value, or null when missing or blank (a cleared search box sends "").</summary>
    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static DateTimeOffset? ParseInstant(string? value, string field, Action<string, string> fail)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            return parsed.ToUniversalTime();
        }

        fail(field, "Must be an ISO 8601 date or date-time, e.g. 2026-11-01T00:00:00Z.");
        return null;
    }
}
