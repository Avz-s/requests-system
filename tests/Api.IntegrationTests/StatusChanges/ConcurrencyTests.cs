using System.Net;
using Microsoft.Extensions.DependencyInjection;
using RequestsSystem.Api.IntegrationTests.TestSupport;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.StatusChanges;

namespace RequestsSystem.Api.IntegrationTests.StatusChanges;

/// <summary>
/// CLAUDE.md: two competing updates give exactly one success, one 409 and one history row.
/// Requests start together behind a gate so they really overlap in the database.
/// </summary>
public sealed class ConcurrencyTests(TestAppFactory shared)
{
    [Fact]
    public async Task Two_parallel_updates_with_the_same_version_give_one_200_one_409_and_one_history_row()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        // Repeat on several requests: one race can be won by timing; many show the rule holds.
        var targets = app.Data.Requests.Where(r => r.Status == RequestStatus.InProgress).Take(10).ToList();
        using var clientA = app.CreateClient("User A");
        using var clientB = app.CreateClient("User B");

        foreach (var target in targets)
        {
            var gate = new TaskCompletionSource();
            var first = Task.Run(async () =>
            {
                await gate.Task;
                return await StatusUpdateTests.PatchAsync(clientA, target.Id, new { newStatus = "Waiting", expectedVersion = target.Version });
            });
            var second = Task.Run(async () =>
            {
                await gate.Task;
                return await StatusUpdateTests.PatchAsync(clientB, target.Id, new { newStatus = "Completed", expectedVersion = target.Version });
            });
            gate.SetResult();
            using var a = await first;
            using var b = await second;

            Assert.Equal(
                [HttpStatusCode.OK, HttpStatusCode.Conflict],
                new[] { a.StatusCode, b.StatusCode }.Order());
            Assert.Equal(target.Version + 1, await app.ScalarAsync<int>($"SELECT version FROM requests WHERE id = {target.Id}"));
            Assert.Equal(target.Version, await app.ScalarAsync<long>($"SELECT count(*) FROM request_status_history WHERE request_id = {target.Id}"));

            // The stored status is the winner's.
            var winner = a.StatusCode == HttpStatusCode.OK ? RequestStatus.Waiting : RequestStatus.Completed;
            Assert.Equal((short)winner, await app.ScalarAsync<short>($"SELECT status FROM requests WHERE id = {target.Id}"));
        }
    }

    [Fact]
    public async Task Ten_parallel_updates_with_the_same_version_give_exactly_one_success()
    {
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);
        var clients = Enumerable.Range(0, 10).Select(i => app.CreateClient($"User {i}")).ToList();
        var gate = new TaskCompletionSource();

        var calls = clients.Select(client => Task.Run(async () =>
        {
            await gate.Task;
            using var response = await StatusUpdateTests.PatchAsync(client, target.Id, new { newStatus = "Waiting", expectedVersion = target.Version });
            return response.StatusCode;
        })).ToList();
        gate.SetResult();
        var statuses = await Task.WhenAll(calls);
        clients.ForEach(c => c.Dispose());

        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(9, statuses.Count(s => s == HttpStatusCode.Conflict));
        Assert.Equal(target.Version, await app.ScalarAsync<long>($"SELECT count(*) FROM request_status_history WHERE request_id = {target.Id}"));
    }

    [Fact]
    public async Task Database_guard_alone_lets_only_one_of_two_parallel_writes_through()
    {
        // Bypasses the service's early version check: both writers pass it, only the conditional UPDATE decides.
        await using var app = await WritableApp.CreateAsync(shared);
        var target = app.Data.Requests.First(r => r.Status == RequestStatus.InProgress);
        await using var scopeA = app.Factory.Services.CreateAsyncScope();
        await using var scopeB = app.Factory.Services.CreateAsyncScope();
        var storeA = scopeA.ServiceProvider.GetRequiredService<IRequestStatusStore>();
        var storeB = scopeB.ServiceProvider.GetRequiredService<IRequestStatusStore>();
        var gate = new TaskCompletionSource();

        var a = Task.Run(async () =>
        {
            await gate.Task;
            return await storeA.TryApplyAsync(target.Id, target.Version, target.Status, RequestStatus.Waiting, "User A", DateTimeOffset.UtcNow, CancellationToken.None);
        });
        var b = Task.Run(async () =>
        {
            await gate.Task;
            return await storeB.TryApplyAsync(target.Id, target.Version, target.Status, RequestStatus.Completed, "User B", DateTimeOffset.UtcNow, CancellationToken.None);
        });
        gate.SetResult();
        var results = await Task.WhenAll(a, b);

        Assert.Single(results, r => r == target.Version + 1);
        Assert.Single(results, r => r is null);
        Assert.Equal(target.Version, await app.ScalarAsync<long>($"SELECT count(*) FROM request_status_history WHERE request_id = {target.Id}"));
    }
}
