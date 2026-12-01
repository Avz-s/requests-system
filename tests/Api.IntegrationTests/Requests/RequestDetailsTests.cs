using System.Net;
using System.Text.Json;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Api.IntegrationTests.Requests;

/// <summary>GET /api/requests/{id} and /api/requests/{id}/history.</summary>
public sealed class RequestDetailsTests(TestAppFactory factory)
{
    [Fact]
    public async Task Details_match_the_stored_request()
    {
        var expected = factory.TestData.Requests[41];
        using var client = factory.CreateClient();

        var dto = await ApiJson.GetAsync<RequestDto>(client, $"/api/requests/{expected.Id}");

        Assert.Equal(
            new RequestDto(expected.Id, expected.Title, expected.OrganizationName, expected.Status, expected.Priority,
                expected.AssignedTo, expected.CreatedAt, expected.UpdatedAt, expected.Version),
            dto);
    }

    [Fact]
    public async Task History_lists_every_change_oldest_first()
    {
        var request = factory.TestData.Requests.First(r => r.Version >= 4);
        var expected = factory.TestData.History.Where(h => h.RequestId == request.Id).ToList();
        using var client = factory.CreateClient();

        var history = await ApiJson.GetAsync<List<StatusHistoryEntryDto>>(client, $"/api/requests/{request.Id}/history");

        Assert.Equal(
            expected.Select(h => (h.PreviousStatus, h.NewStatus, h.ChangedAt, h.ChangedBy)),
            history.Select(h => (h.PreviousStatus, h.NewStatus, h.ChangedAt, h.ChangedBy)));
    }

    [Fact]
    public async Task History_of_a_request_that_never_changed_is_empty()
    {
        var request = factory.TestData.Requests.First(r => r.Version == 1);
        using var client = factory.CreateClient();

        var history = await ApiJson.GetAsync<List<StatusHistoryEntryDto>>(client, $"/api/requests/{request.Id}/history");

        Assert.Empty(history);
    }

    [Theory]
    [InlineData("/api/requests/999999")]
    [InlineData("/api/requests/999999/history")]
    public async Task Missing_request_returns_404_problem(string url)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri(url, UriKind.Relative), TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", json.RootElement.GetProperty("code").GetString());
    }
}
