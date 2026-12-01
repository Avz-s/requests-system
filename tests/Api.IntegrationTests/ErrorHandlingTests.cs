using System.Net;
using System.Text.Json;
using RequestsSystem.Api.IntegrationTests.TestSupport;

namespace RequestsSystem.Api.IntegrationTests;

/// <summary>Every error is ProblemDetails with a stable code; nothing internal or sensitive leaks.</summary>
public sealed class ErrorHandlingTests(TestAppFactory factory)
{
    [Fact]
    public async Task Unhandled_exception_returns_500_problem_without_internals()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/test/errors/unhandled", UriKind.Relative), TestContext.Current.CancellationToken);
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        using var json = JsonDocument.Parse(body);
        Assert.Equal("internal_error", json.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrEmpty(json.RootElement.GetProperty("traceId").GetString()));
        Assert.DoesNotContain(ErrorTestController.SecretMessage, body, StringComparison.Ordinal);
        Assert.DoesNotContain("InvalidOperationException", body, StringComparison.Ordinal);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);

        // Logged once, by GlobalExceptionHandler; the framework middleware stays quiet for handled exceptions.
        Assert.Contains(factory.Logs.Entries, e => e.StartsWith("Error RequestsSystem.Api.Errors.GlobalExceptionHandler", StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs.Entries, e => e.StartsWith("Error Microsoft.AspNetCore.Diagnostics", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Validation_exception_returns_400_with_field_errors()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/test/errors/validation", UriKind.Relative), TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
        var messages = json.RootElement.GetProperty("errors").GetProperty("pageSize");
        Assert.Equal("Page size must be between 1 and 100.", messages[0].GetString());
    }

    [Fact]
    public async Task Model_binding_error_returns_400_problem_with_code()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/test/errors/binding?number=abc", UriKind.Relative), TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty("number", out _));
    }

    [Fact]
    public async Task Unknown_route_returns_404_problem_with_code()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/does-not-exist", UriKind.Relative), TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("not_found", json.RootElement.GetProperty("code").GetString());
    }

    [Fact]
    public async Task Logs_contain_route_template_but_never_query_values()
    {
        const string searchText = "private-search-text-7f3a";
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri($"/test/errors/unhandled?search={searchText}", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Contains(factory.Logs.Entries, e => e.Contains("HTTP GET test/errors/unhandled responded 500", StringComparison.Ordinal));
        Assert.DoesNotContain(factory.Logs.Entries, e => e.Contains(searchText, StringComparison.Ordinal));
    }
}
