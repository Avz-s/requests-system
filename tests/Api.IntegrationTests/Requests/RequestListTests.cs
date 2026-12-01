using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Api.IntegrationTests.Requests;

/// <summary>
/// GET /api/requests against the known dataset. Expected results are computed in memory
/// from the same generated rows, so each test checks the SQL the API produced.
/// </summary>
public sealed class RequestListTests(TestAppFactory factory)
{
    private IReadOnlyList<RequestEntity> Rows => factory.TestData.Requests;

    [Fact]
    public async Task Default_is_first_page_of_25_newest_first()
    {
        var page = await ListAsync("");

        Assert.Equal(1, page.Page);
        Assert.Equal(25, page.PageSize);
        Assert.Equal(TestAppFactory.TestDataCount, page.TotalCount);
        Assert.Equal(80, page.TotalPages);
        Assert.Equal(Sorted(Rows, r => r.CreatedAt, descending: true).Take(25).Select(r => r.Id), page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Returns_dto_fields_and_enums_as_names()
    {
        using var client = factory.CreateClient();
        using var response = await client.GetAsync(new Uri("/api/requests?pageSize=1&sortBy=createdAt&sortDir=asc", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var expected = Sorted(Rows, r => r.CreatedAt, descending: false).First();

        Assert.Contains($"\"status\":\"{expected.Status}\"", body, StringComparison.Ordinal);
        Assert.Contains($"\"priority\":\"{expected.Priority}\"", body, StringComparison.Ordinal);
        Assert.Contains("\"version\":", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Combined_filters_match_in_memory_result()
    {
        var organization = Rows.GroupBy(r => r.OrganizationName).OrderByDescending(g => g.Count()).First().Key;
        var from = new DateTimeOffset(2025, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var to = new DateTimeOffset(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);
        var expected = Rows.Where(r =>
                (r.Status == RequestStatus.InProgress || r.Status == RequestStatus.Waiting) &&
                r.Priority != RequestPriority.Low &&
                r.OrganizationName == organization &&
                r.CreatedAt >= from && r.CreatedAt < to)
            .ToList();
        Assert.NotEmpty(expected);

        var page = await ListAsync(
            $"status=InProgress&status=Waiting&priority=Medium&priority=High&organizationName={Uri.EscapeDataString(organization)}" +
            "&dateFrom=2025-06-01T00:00:00Z&dateTo=2026-06-01T00:00:00Z&pageSize=100");

        Assert.Equal(expected.Count, page.TotalCount);
        Assert.Equal(Sorted(expected, r => r.CreatedAt, descending: true).Select(r => r.Id), page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task UpdatedAt_range_uses_updated_date()
    {
        var from = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        var expected = Rows.Count(r => r.UpdatedAt >= from);

        var page = await ListAsync("dateField=updatedAt&dateFrom=2026-11-01");

        Assert.Equal(expected, page.TotalCount);
        Assert.NotEqual(Rows.Count(r => r.CreatedAt >= from), expected);
    }

    [Fact]
    public async Task Unassigned_and_assignee_filters()
    {
        var assignee = Rows.First(r => r.AssignedTo is not null).AssignedTo!;

        var unassigned = await ListAsync("unassigned=true");
        var byAssignee = await ListAsync($"assignedTo={Uri.EscapeDataString(assignee)}");

        Assert.Equal(Rows.Count(r => r.AssignedTo is null), unassigned.TotalCount);
        Assert.Equal(Rows.Count(r => r.AssignedTo == assignee), byAssignee.TotalCount);
        Assert.All(byAssignee.Items, i => Assert.Equal(assignee, i.AssignedTo));
    }

    [Theory]
    [InlineData("PAYROLL")]
    [InlineData("payroll")]
    [InlineData("תלוש")]
    [InlineData("Ltd")]
    [InlineData("בע\"מ")]
    public async Task Search_is_a_case_insensitive_substring_of_title_or_organization(string term)
    {
        var expected = Rows.Count(r =>
            r.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            r.OrganizationName.Contains(term, StringComparison.OrdinalIgnoreCase));
        Assert.True(expected > 0, "Test data should contain the term.");

        var page = await ListAsync($"search={Uri.EscapeDataString(term)}");

        Assert.Equal(expected, page.TotalCount);
    }

    [Theory]
    [InlineData("%%%")]
    [InlineData("___")]
    [InlineData("a_b")]
    public async Task Search_wildcards_are_literal(string term)
    {
        var page = await ListAsync($"search={Uri.EscapeDataString(term)}");

        Assert.Equal(0, page.TotalCount);
    }

    [Theory]
    [InlineData("createdAt", "asc")]
    [InlineData("createdAt", "desc")]
    [InlineData("updatedAt", "asc")]
    [InlineData("updatedAt", "desc")]
    [InlineData("priority", "asc")]
    [InlineData("priority", "desc")]
    [InlineData("status", "asc")]
    [InlineData("status", "desc")]
    public async Task Sorts_by_field_and_direction_with_id_tie_breaker(string field, string direction)
    {
        var descending = direction == "desc";
        IEnumerable<RequestEntity> expected = field switch
        {
            "createdAt" => Sorted(Rows, r => r.CreatedAt, descending),
            "updatedAt" => Sorted(Rows, r => r.UpdatedAt, descending),
            "priority" => Sorted(Rows, r => r.Priority, descending),
            _ => Sorted(Rows, r => r.Status, descending),
        };

        var page = await ListAsync($"sortBy={field}&sortDir={direction}&page=3&pageSize=50");

        Assert.Equal(expected.Skip(100).Take(50).Select(r => r.Id), page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Title_sort_follows_the_database_collation()
    {
        var expectedIds = new List<int>();
        var dataSource = factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using (var command = dataSource.CreateCommand("SELECT id FROM requests ORDER BY title, id LIMIT 50"))
        await using (var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken))
        {
            while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            {
                expectedIds.Add(reader.GetInt32(0));
            }
        }

        var page = await ListAsync("sortBy=title&sortDir=asc&pageSize=50");

        Assert.Equal(expectedIds, page.Items.Select(i => i.Id));
    }

    [Fact]
    public async Task Paging_through_many_ties_returns_every_row_exactly_once()
    {
        var seen = new List<int>();
        for (var number = 1; number <= TestAppFactory.TestDataCount / 100; number++)
        {
            var page = await ListAsync($"sortBy=priority&sortDir=asc&page={number}&pageSize=100");
            seen.AddRange(page.Items.Select(i => i.Id));
        }

        Assert.Equal(TestAppFactory.TestDataCount, seen.Count);
        Assert.Equal(TestAppFactory.TestDataCount, seen.Distinct().Count());
        Assert.Equal(Sorted(Rows, r => r.Priority, descending: false).Select(r => r.Id), seen);
    }

    [Fact]
    public async Task Page_after_the_last_is_empty_with_the_total()
    {
        var page = await ListAsync("page=1000&pageSize=100");

        Assert.Empty(page.Items);
        Assert.Equal(TestAppFactory.TestDataCount, page.TotalCount);
    }

    private async Task<PagedResult<RequestDto>> ListAsync(string query)
    {
        using var client = factory.CreateClient();
        return await ApiJson.GetAsync<PagedResult<RequestDto>>(client, "/api/requests?" + query);
    }

    private static IEnumerable<RequestEntity> Sorted<TKey>(IEnumerable<RequestEntity> rows, Func<RequestEntity, TKey> key, bool descending) =>
        descending
            ? rows.OrderByDescending(key).ThenByDescending(r => r.Id)
            : rows.OrderBy(key).ThenBy(r => r.Id);
}
