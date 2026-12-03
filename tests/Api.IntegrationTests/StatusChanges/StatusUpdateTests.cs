using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Api.IntegrationTests.StatusChanges;

/// <summary>PATCH /api/requests/{id}/status on its own database (Q02, Q04, Q10, Q25).</summary>
public sealed class StatusUpdateTests(TestAppFactory shared)
{
    [Fact]
    public async Task Allowed_change_returns_the_updated_request_and_writes_one_history_row()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);
        using var client = app.CreateClient();
        var before = DateTimeOffset.UtcNow.AddSeconds(-1);

        using var response = await PatchAsync(client, target.Id, new { newStatus = "Waiting", expectedVersion = target.Version });
        var updated = await response.Content.ReadFromJsonAsync<RequestDto>(ApiJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(RequestStatus.Waiting, updated!.Status);
        Assert.Equal(target.Version + 1, updated.Version);
        Assert.True(updated.UpdatedAt >= before);

        // The stored row and the response agree, and exactly one history row was added.
        var stored = await ApiJson.GetAsync<RequestDto>(client, $"/api/requests/{target.Id}");
        Assert.Equal(updated, stored);
        var history = await ApiJson.GetAsync<List<StatusHistoryEntryDto>>(client, $"/api/requests/{target.Id}/history");
        Assert.Equal(target.Version, history.Count);
        var last = history[^1];
        Assert.Equal((RequestStatus.InProgress, RequestStatus.Waiting, WritableApp.DefaultUser), (last.PreviousStatus, last.NewStatus, last.ChangedBy));
        Assert.Equal(updated.UpdatedAt, last.ChangedAt);
    }

    [Fact]
    public async Task Hebrew_user_name_sent_percent_encoded_is_stored_decoded()
    {
        const string hebrewName = "מיכל אברהם";
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.New);
        using var client = app.CreateClient(hebrewName);

        using var response = await PatchAsync(client, target.Id, new { newStatus = "InProgress", expectedVersion = target.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(hebrewName, await app.ScalarAsync<string>($"SELECT changed_by FROM request_status_history WHERE request_id = {target.Id}"));
    }

    [Fact]
    public async Task Stale_version_returns_409_with_the_current_state_and_writes_nothing()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress && r.Version > 1);
        using var client = app.CreateClient();

        using var response = await PatchAsync(client, target.Id, new { newStatus = "Waiting", expectedVersion = target.Version - 1 });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("version_conflict", json.RootElement.GetProperty("code").GetString());
        Assert.Equal(target.Version, json.RootElement.GetProperty("currentVersion").GetInt32());
        Assert.Equal("InProgress", json.RootElement.GetProperty("currentStatus").GetString());
        await AssertUnchangedAsync(app, target);
    }

    [Theory]
    [InlineData(RequestStatus.Completed, "InProgress", new string[0])]
    [InlineData(RequestStatus.New, "Completed", new[] { "InProgress" })]
    [InlineData(RequestStatus.InProgress, "InProgress", new[] { "Waiting", "Completed" })]
    public async Task Disallowed_transition_returns_422_with_allowed_targets(RequestStatus from, string to, string[] allowed)
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == from);
        using var client = app.CreateClient();

        using var response = await PatchAsync(client, target.Id, new { newStatus = to, expectedVersion = target.Version });
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("invalid_transition", json.RootElement.GetProperty("code").GetString());
        Assert.Equal(allowed, json.RootElement.GetProperty("allowedTargets").EnumerateArray().Select(e => e.GetString()));
        await AssertUnchangedAsync(app, target);
    }

    [Fact]
    public async Task Missing_request_returns_404()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        using var client = app.CreateClient();

        using var response = await PatchAsync(client, 999_999, new { newStatus = "Waiting", expectedVersion = 1 });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null, """{"newStatus":"Waiting","expectedVersion":1}""", "X-User-Name")]
    [InlineData("%20%20", """{"newStatus":"Waiting","expectedVersion":1}""", "X-User-Name")]
    [InlineData("bad%zzname", """{"newStatus":"Waiting","expectedVersion":1}""", "X-User-Name")]
    [InlineData("%FF%FE", """{"newStatus":"Waiting","expectedVersion":1}""", "X-User-Name")]
    [InlineData("TOO_LONG", """{"newStatus":"Waiting","expectedVersion":1}""", "X-User-Name")]
    [InlineData("Dana", """{"newStatus":"Closed","expectedVersion":1}""", "newStatus")]
    [InlineData("Dana", """{"newStatus":9,"expectedVersion":1}""", "newStatus")]
    [InlineData("Dana", """{"expectedVersion":1}""", "newStatus")]
    [InlineData("Dana", """{"newStatus":"Waiting"}""", "expectedVersion")]
    [InlineData("Dana", """{"newStatus":"Waiting","expectedVersion":0}""", "expectedVersion")]
    public async Task Invalid_input_returns_400_and_writes_nothing(string? rawHeader, string body, string field)
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress && r.Version == 2);
        using var client = app.CreateClient(userName: null);
        using var request = new HttpRequestMessage(HttpMethod.Patch, new Uri($"/api/requests/{target.Id}/status", UriKind.Relative))
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (rawHeader is not null)
        {
            request.Headers.Add("X-User-Name", rawHeader == "TOO_LONG" ? new string('a', 101) : rawHeader);
        }

        using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
        var keys = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
        Assert.True(keys.Exists(k => k.Contains(field, StringComparison.OrdinalIgnoreCase)), $"Expected '{field}', got: {string.Join(", ", keys)}");
        await AssertUnchangedAsync(app, target);
    }

    /// <summary>
    /// Q33: a status the API does not know gets the same clear message as a missing one,
    /// under the field name, with no framework JSON error or internal type names.
    /// </summary>
    [Theory]
    [InlineData("\"Closed\"")]
    [InlineData("\"1\"")]
    [InlineData("\"New,Waiting\"")]
    [InlineData("99")]
    [InlineData("true")]
    [InlineData("{}")]
    [InlineData("""{"name":"New","nested":[1,{"a":2}]}""")]
    [InlineData("[\"New\"]")]
    public async Task Unknown_status_gets_the_clear_validation_message(string newStatus)
    {
        await using var app = await WritableApp.CreateAsync(shared);
        using var client = app.CreateClient();
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);

        using var response = await client.PatchAsync(
            new Uri($"/api/requests/{target.Id}/status", UriKind.Relative),
            new StringContent($$"""{"newStatus":{{newStatus}},"expectedVersion":{{target.Version}}}""", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        await AssertClearStatusErrorAsync(response);
        await AssertUnchangedAsync(app, target);
    }

    [Fact]
    public async Task Status_names_are_read_in_any_case()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        using var client = app.CreateClient();
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);

        using var response = await PatchAsync(client, target.Id, new { newStatus = "waiting", expectedVersion = target.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    internal static async Task AssertClearStatusErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(!body.Contains("RequestsSystem", StringComparison.Ordinal), body); // no internal type names
        using var json = JsonDocument.Parse(body);
        var error = Assert.Single(json.RootElement.GetProperty("errors").EnumerateObject());
        Assert.Equal("newStatus", error.Name);
        Assert.Equal("Required: New, InProgress, Waiting or Completed.", Assert.Single(error.Value.EnumerateArray()).GetString());
    }

    [Fact]
    public async Task Logs_never_contain_the_user_name()
    {
        const string userName = "Private Person 3c9e";
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.Waiting);
        using var client = app.CreateClient(userName);

        using var response = await PatchAsync(client, target.Id, new { newStatus = "InProgress", expectedVersion = target.Version });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(app.Factory.Logs.Entries, e => e.Contains($"Status change for request {target.Id}: Updated", StringComparison.Ordinal));
        Assert.DoesNotContain(app.Factory.Logs.Entries, e => e.Contains(userName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Update_and_history_share_one_transaction()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);
        await using var scope = app.Factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IRequestStatusStore>();

        // The UPDATE succeeds, then the history insert fails (changed_by is limited to 100 characters).
        await Assert.ThrowsAsync<DbUpdateException>(() => store.TryApplyAsync(
            target.Id, target.Version, target.Status, RequestStatus.Waiting, new string('x', 101), DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken));

        await AssertUnchangedAsync(app, target);
    }

    [Fact]
    public async Task Store_refuses_a_stale_version_even_without_the_early_check()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress && r.Version > 1);
        await using var scope = app.Factory.Services.CreateAsyncScope();
        var store = scope.ServiceProvider.GetRequiredService<IRequestStatusStore>();

        var result = await store.TryApplyAsync(
            target.Id, target.Version - 1, target.Status, RequestStatus.Waiting, "Dana", DateTimeOffset.UtcNow,
            TestContext.Current.CancellationToken);

        Assert.Null(result);
        await AssertUnchangedAsync(app, target);
    }

    internal static Task<HttpResponseMessage> PatchAsync(HttpClient client, int id, object body) =>
        client.PatchAsJsonAsync(new Uri($"/api/requests/{id}/status", UriKind.Relative), body, TestContext.Current.CancellationToken);

    private static async Task AssertUnchangedAsync(WritableApp app, RequestEntity seeded)
    {
        Assert.Equal(seeded.Version, await app.ScalarAsync<int>($"SELECT version FROM requests WHERE id = {seeded.Id}"));
        Assert.Equal((short)seeded.Status, await app.ScalarAsync<short>($"SELECT status FROM requests WHERE id = {seeded.Id}"));
        Assert.Equal(seeded.Version - 1, await app.ScalarAsync<long>($"SELECT count(*) FROM request_status_history WHERE request_id = {seeded.Id}"));
    }
}
