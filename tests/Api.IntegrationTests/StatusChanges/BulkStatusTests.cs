using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.StatusChanges;

namespace RequestsSystem.Api.IntegrationTests.StatusChanges;

/// <summary>POST /api/requests/bulk-status on its own database (Q03: partial success, a result per item).</summary>
public sealed class BulkStatusTests(TestAppFactory shared)
{
    private const string Url = "/api/requests/bulk-status";

    [Fact]
    public async Task Mixed_items_get_one_outcome_each_and_only_the_valid_ones_are_written()
    {
        const string userName = "מיכל אברהם";
        await using var app = await WritableApp.CreateAsync(shared);
        var inProgress = app.Data.Requests.Where(r => r.Status == RequestStatus.InProgress && r.Version > 1).Take(2).ToList();
        var valid = inProgress[0];
        var stale = inProgress[1];
        var completed = app.Data.Requests.First(r => r.Status == RequestStatus.Completed);
        var historyBefore = await app.ScalarAsync<long>("SELECT count(*) FROM request_status_history");
        using var client = app.CreateClient(userName);

        using var response = await PostAsync(client, new
        {
            newStatus = "Waiting",
            items = new object[]
            {
                new { id = valid.Id, expectedVersion = valid.Version },
                new { id = 999_999, expectedVersion = 1 },
                new { id = stale.Id, expectedVersion = stale.Version - 1 },
                new { id = completed.Id, expectedVersion = completed.Version },
            },
        });
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        var result = JsonSerializer.Deserialize<BulkStatusResultDto>(body, ApiJson.Options)!;

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((4, 1, 1, 1, 1), (result.Total, result.Updated, result.NotFound, result.Conflicts, result.InvalidTransitions));
        Assert.Equal([valid.Id, 999_999, stale.Id, completed.Id], result.Items.Select(i => i.RequestId));
        Assert.Equal(
            [StatusChangeOutcomeKind.Updated, StatusChangeOutcomeKind.NotFound, StatusChangeOutcomeKind.Conflict, StatusChangeOutcomeKind.InvalidTransition],
            result.Items.Select(i => i.Kind));

        // Each item shows the request as it is now: new version for the update, current one for the rest.
        Assert.Equal((RequestStatus.Waiting, valid.Version + 1), (result.Items[0].Request!.Status, result.Items[0].Request!.Version));
        Assert.Null(result.Items[1].Request);
        Assert.Equal(stale.Version, result.Items[2].Request!.Version);
        Assert.Equal(RequestStatus.Completed, result.Items[3].Request!.Status);

        // Wire format: outcome names as strings, and the allowed targets for the client to offer.
        using var json = JsonDocument.Parse(body);
        var rejected = json.RootElement.GetProperty("items")[3];
        Assert.Equal("InvalidTransition", rejected.GetProperty("kind").GetString());
        Assert.Equal(0, rejected.GetProperty("allowedTargets").GetArrayLength());

        // Only the valid item changed, with exactly one history row naming the caller.
        Assert.Equal(historyBefore + 1, await app.ScalarAsync<long>("SELECT count(*) FROM request_status_history"));
        Assert.Equal(userName, await app.ScalarAsync<string>(
            $"SELECT changed_by FROM request_status_history WHERE request_id = {valid.Id} ORDER BY id DESC LIMIT 1"));
        Assert.Equal(stale.Version, await app.ScalarAsync<int>($"SELECT version FROM requests WHERE id = {stale.Id}"));
        Assert.Equal(completed.Version, await app.ScalarAsync<int>($"SELECT version FROM requests WHERE id = {completed.Id}"));

        // Counts are logged; the user name is not.
        Assert.Contains(app.Factory.Logs.Entries, e => e.Contains("Bulk status change of 4 requests: 1 updated", StringComparison.Ordinal));
        Assert.DoesNotContain(app.Factory.Logs.Entries, e => e.Contains(userName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task One_hundred_items_are_accepted()
    {
        // About a fifth of the seeded requests are New; 1,000 rows give enough of them.
        await using var app = await WritableApp.CreateAsync(shared, requestCount: 1000);
        var targets = app.Data.Requests.Where(r => r.Status == RequestStatus.New).Take(StatusChangeService.MaxBulkItems).ToList();
        Assert.Equal(StatusChangeService.MaxBulkItems, targets.Count);
        using var client = app.CreateClient();

        using var response = await PostAsync(client, new
        {
            newStatus = "InProgress",
            items = targets.Select(t => new { id = t.Id, expectedVersion = t.Version }),
        });
        var result = await response.Content.ReadFromJsonAsync<BulkStatusResultDto>(ApiJson.Options, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((100, 100), (result!.Total, result.Updated));
    }

    private static List<(string? RawHeader, string Body, string Field)> InvalidInputs()
    {
        var oneItem = """[{"id":1,"expectedVersion":1}]""";
        var tooMany = "[" + string.Join(",", Enumerable.Range(1, 101).Select(i => $$"""{"id":{{i}},"expectedVersion":1}""")) + "]";
        return
        [
            (null, $$"""{"newStatus":"Waiting","items":{{oneItem}}}""", "X-User-Name"),
            ("%FF", $$"""{"newStatus":"Waiting","items":{{oneItem}}}""", "X-User-Name"),
            ("Dana", $$"""{"newStatus":"Closed","items":{{oneItem}}}""", "newStatus"),
            ("Dana", $$"""{"items":{{oneItem}}}""", "newStatus"),
            ("Dana", """{"newStatus":"Waiting"}""", "items"),
            ("Dana", """{"newStatus":"Waiting","items":[]}""", "items"),
            ("Dana", $$"""{"newStatus":"Waiting","items":{{tooMany}}}""", "items"),
            ("Dana", """{"newStatus":"Waiting","items":[{"id":1,"expectedVersion":1},{"id":1,"expectedVersion":2}]}""", "items"),
            ("Dana", """{"newStatus":"Waiting","items":[{"id":1}]}""", "items[0].expectedVersion"),
            ("Dana", """{"newStatus":"Waiting","items":[{"id":1,"expectedVersion":1},{"expectedVersion":1}]}""", "items[1].id"),
        ];
    }

    [Fact]
    public async Task Invalid_input_returns_400_and_writes_nothing()
    {
        // One database for all cases: each must leave it untouched.
        await using var app = await WritableApp.CreateAsync(shared);
        var historyBefore = await app.ScalarAsync<long>("SELECT count(*) FROM request_status_history");
        var versionsBefore = await app.ScalarAsync<long>("SELECT sum(version) FROM requests");
        using var client = app.CreateClient(userName: null);

        foreach (var (rawHeader, body, field) in InvalidInputs())
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(Url, UriKind.Relative))
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            if (rawHeader is not null)
            {
                request.Headers.Add("X-User-Name", rawHeader);
            }

            using var response = await client.SendAsync(request, TestContext.Current.CancellationToken);
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));

            Assert.True(response.StatusCode == HttpStatusCode.BadRequest, $"{(int)response.StatusCode} for {field}");
            Assert.Equal("validation_failed", json.RootElement.GetProperty("code").GetString());
            var keys = json.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
            Assert.True(keys.Exists(k => k.Contains(field, StringComparison.OrdinalIgnoreCase)), $"Expected '{field}', got: {string.Join(", ", keys)}");
        }

        Assert.Equal(historyBefore, await app.ScalarAsync<long>("SELECT count(*) FROM request_status_history"));
        Assert.Equal(versionsBefore, await app.ScalarAsync<long>("SELECT sum(version) FROM requests"));
    }

    [Fact]
    public async Task Unknown_target_status_gets_the_clear_validation_message()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        using var client = app.CreateClient();

        using var response = await client.PostAsync(
            new Uri(Url, UriKind.Relative),
            new StringContent("""{"newStatus":"Closed","items":[{"id":1,"expectedVersion":1}]}""", Encoding.UTF8, "application/json"),
            TestContext.Current.CancellationToken);

        await StatusUpdateTests.AssertClearStatusErrorAsync(response); // Q33: same answer as a single change
    }

    [Fact]
    public async Task Bulk_and_single_update_racing_for_one_request_give_exactly_one_success()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var targets = app.Data.Requests.Where(r => r.Status == RequestStatus.InProgress).Take(10).ToList();
        using var bulkClient = app.CreateClient("Bulk User");
        using var singleClient = app.CreateClient("Single User");

        foreach (var target in targets)
        {
            var gate = new TaskCompletionSource();
            var bulk = Task.Run(async () =>
            {
                await gate.Task;
                using var response = await PostAsync(bulkClient, new { newStatus = "Waiting", items = new[] { new { id = target.Id, expectedVersion = target.Version } } });
                return (await response.Content.ReadFromJsonAsync<BulkStatusResultDto>(ApiJson.Options, TestContext.Current.CancellationToken))!.Items[0].Kind;
            });
            var single = Task.Run(async () =>
            {
                await gate.Task;
                using var response = await StatusUpdateTests.PatchAsync(singleClient, target.Id, new { newStatus = "Completed", expectedVersion = target.Version });
                return response.StatusCode;
            });
            gate.SetResult();

            var bulkWon = await bulk == StatusChangeOutcomeKind.Updated;
            var singleWon = await single == HttpStatusCode.OK;
            Assert.True(bulkWon != singleWon, $"Request {target.Id}: bulk {await bulk}, single {await single}");
            Assert.Equal(bulkWon ? StatusChangeOutcomeKind.Updated : StatusChangeOutcomeKind.Conflict, await bulk);
            Assert.Equal(bulkWon ? HttpStatusCode.Conflict : HttpStatusCode.OK, await single);
            Assert.Equal(target.Version, await app.ScalarAsync<long>($"SELECT count(*) FROM request_status_history WHERE request_id = {target.Id}"));
        }
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, object body) =>
        client.PostAsJsonAsync(new Uri(Url, UriKind.Relative), body, TestContext.Current.CancellationToken);
}
