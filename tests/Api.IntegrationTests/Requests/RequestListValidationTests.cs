using System.Net;
using System.Text.Json;

namespace RequestsSystem.Api.IntegrationTests.Requests;

/// <summary>Invalid list parameters return 400 ProblemDetails naming the parameter (HTTP wiring; rules are unit-tested in Core.Tests).</summary>
public sealed class RequestListValidationTests(TestAppFactory factory)
{
    [Theory]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=101", "pageSize")]
    [InlineData("page=0", "page")]
    [InlineData("sortBy=name", "sortBy")]
    [InlineData("sortDir=up", "sortDir")]
    [InlineData("status=Closed", "status")]
    [InlineData("status=9", "status")]
    [InlineData("priority=Urgent", "priority")]
    [InlineData("dateField=dueAt", "dateField")]
    [InlineData("dateFrom=yesterday", "dateFrom")]
    [InlineData("dateFrom=2026-02-01&dateTo=2026-01-01", "dateTo")]
    [InlineData("search=ab", "search")]
    [InlineData("assignedTo=Noa%20Levi&unassigned=true", "unassigned")]
    public async Task Invalid_parameter_returns_400_naming_it(string query, string field)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/requests?" + query, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
        var keys = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.True(keys.Contains(field, StringComparer.Ordinal), $"Expected error key '{field}', got: {string.Join(", ", keys)}");
    }

    [Fact]
    public async Task Search_of_101_characters_is_rejected_and_not_echoed()
    {
        var search = new string('x', 101);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/requests?search=" + search, UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.DoesNotContain(search, body, StringComparison.Ordinal);
    }
}
