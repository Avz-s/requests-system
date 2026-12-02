using System.Net;
using System.Text.Json;

namespace RequestsSystem.Api.IntegrationTests;

/// <summary>OpenAPI document and Swagger UI are served when OpenApi:Enabled is true.</summary>
public sealed class OpenApiTests(TestAppFactory factory)
{
    [Fact]
    public async Task Document_lists_the_request_endpoints_with_enum_names()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var json = JsonDocument.Parse(body);
        var paths = json.RootElement.GetProperty("paths").EnumerateObject().Select(p => p.Name).ToList();
        Assert.Contains("/api/requests", paths);
        Assert.Contains("/api/requests/{id}", paths);
        Assert.Contains("/api/requests/{id}/history", paths);
        Assert.Contains("/api/requests/{id}/status", paths);
        Assert.Contains("/api/requests/bulk-status", paths);
        Assert.Contains("/api/requests/aggregations", paths);
        Assert.Contains("/api/lookups/assignees", paths);
        Assert.Contains("/api/lookups/organizations", paths);

        // The aggregations take filters only; sorting and paging belong to the list.
        var aggregationParameters = json.RootElement.GetProperty("paths").GetProperty("/api/requests/aggregations")
            .GetProperty("get").GetProperty("parameters").EnumerateArray()
            .Select(p => p.GetProperty("name").GetString()).ToList();
        Assert.Contains("search", aggregationParameters, StringComparer.OrdinalIgnoreCase);
        Assert.DoesNotContain("pageSize", aggregationParameters, StringComparer.OrdinalIgnoreCase);
        Assert.Contains("\"InProgress\"", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Swagger_ui_is_served()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/swagger/index.html", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
