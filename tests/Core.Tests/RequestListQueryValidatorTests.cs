using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.Tests;

/// <summary>List parameter rules (Q11–Q14): defaults, normalization and every rejection.</summary>
public sealed class RequestListQueryValidatorTests
{
    [Fact]
    public void Empty_query_gets_the_defaults()
    {
        var criteria = RequestListQueryValidator.Validate(new RequestListQuery());

        Assert.Equal(1, criteria.Page);
        Assert.Equal(25, criteria.PageSize);
        Assert.Equal(RequestSortField.CreatedAt, criteria.SortBy);
        Assert.Equal(SortDirection.Desc, criteria.SortDir);
        Assert.Equal(RequestDateField.CreatedAt, criteria.DateField);
        Assert.Empty(criteria.Statuses);
        Assert.Null(criteria.Search);
    }

    [Fact]
    public void Text_is_trimmed_and_blank_means_absent()
    {
        var criteria = RequestListQueryValidator.Validate(new RequestListQuery
        {
            Search = "  payroll  ",
            AssignedTo = "   ",
            OrganizationName = " Acme Ltd ",
        });

        Assert.Equal("payroll", criteria.Search);
        Assert.Null(criteria.AssignedTo);
        Assert.Equal("Acme Ltd", criteria.OrganizationName);
    }

    [Fact]
    public void Repeated_statuses_are_deduplicated()
    {
        var criteria = RequestListQueryValidator.Validate(new RequestListQuery
        {
            Status = [RequestStatus.New, RequestStatus.New, RequestStatus.Waiting],
        });

        Assert.Equal([RequestStatus.New, RequestStatus.Waiting], criteria.Statuses);
    }

    [Theory]
    [InlineData("2026-11-01", "2026-11-01T00:00:00+00:00")]
    [InlineData("2026-11-01T10:00:00Z", "2026-11-01T10:00:00+00:00")]
    [InlineData("2026-11-01T02:00:00+02:00", "2026-11-01T00:00:00+00:00")]
    public void Dates_are_read_as_UTC_instants(string input, string expectedUtc)
    {
        var criteria = RequestListQueryValidator.Validate(new RequestListQuery { DateFrom = input });

        Assert.Equal(DateTimeOffset.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture), criteria.DateFrom);
        Assert.Equal(TimeSpan.Zero, criteria.DateFrom!.Value.Offset);
    }

    [Fact]
    public void Search_boundaries_3_and_100_are_accepted()
    {
        RequestListQueryValidator.Validate(new RequestListQuery { Search = "abc" });
        RequestListQueryValidator.Validate(new RequestListQuery { Search = new string('a', 100) });
    }

    public static TheoryData<RequestListQuery, string> InvalidQueries() => new()
    {
        { new RequestListQuery { Page = 0 }, "page" },
        { new RequestListQuery { Page = RequestListQueryValidator.MaxPage + 1 }, "page" },
        { new RequestListQuery { PageSize = 0 }, "pageSize" },
        { new RequestListQuery { PageSize = 101 }, "pageSize" },
        { new RequestListQuery { Search = "ab" }, "search" },
        { new RequestListQuery { Search = new string('a', 101) }, "search" },
        { new RequestListQuery { Status = [(RequestStatus)9] }, "status" },
        { new RequestListQuery { Priority = [(RequestPriority)0] }, "priority" },
        { new RequestListQuery { SortBy = (RequestSortField)99 }, "sortBy" },
        { new RequestListQuery { SortDir = (SortDirection)99 }, "sortDir" },
        { new RequestListQuery { DateField = (RequestDateField)99 }, "dateField" },
        { new RequestListQuery { DateFrom = "not a date" }, "dateFrom" },
        { new RequestListQuery { DateTo = "2026-13-01" }, "dateTo" },
        { new RequestListQuery { DateFrom = "2026-02-01", DateTo = "2026-02-01" }, "dateTo" },
        { new RequestListQuery { AssignedTo = new string('a', 101) }, "assignedTo" },
        { new RequestListQuery { AssignedTo = "Noa Levi", Unassigned = true }, "unassigned" },
        { new RequestListQuery { OrganizationName = new string('a', 201) }, "organizationName" },
    };

    [Theory]
    [MemberData(nameof(InvalidQueries))]
    public void Invalid_value_is_rejected_under_its_parameter_name(RequestListQuery query, string field)
    {
        var error = Assert.Throws<ValidationException>(() => RequestListQueryValidator.Validate(query));

        Assert.True(error.Errors.ContainsKey(field), $"Expected '{field}', got: {string.Join(", ", error.Errors.Keys)}");
    }

    [Fact]
    public void ValidateFilters_applies_the_same_filter_rules_and_keeps_list_defaults()
    {
        var error = Assert.Throws<ValidationException>(() =>
            RequestListQueryValidator.ValidateFilters(new RequestFilterQuery { Search = "ab", Status = [(RequestStatus)9] }));
        var criteria = RequestListQueryValidator.ValidateFilters(new RequestFilterQuery { Priority = [RequestPriority.High] });

        Assert.Equal(["search", "status"], error.Errors.Keys.Order(StringComparer.Ordinal));
        Assert.Equal([RequestPriority.High], criteria.Priorities);
        Assert.Equal(1, criteria.Page);
    }

    [Fact]
    public void All_errors_are_reported_together()
    {
        var error = Assert.Throws<ValidationException>(() =>
            RequestListQueryValidator.Validate(new RequestListQuery { Page = 0, PageSize = 0, Search = "a" }));

        Assert.Equal(["page", "pageSize", "search"], error.Errors.Keys.Order(StringComparer.Ordinal));
    }
}
