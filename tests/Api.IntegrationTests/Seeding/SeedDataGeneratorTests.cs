using RequestsSystem.Core.Domain;
using RequestsSystem.Infrastructure.Persistence;
using RequestsSystem.Infrastructure.Seeding;

namespace RequestsSystem.Api.IntegrationTests.Seeding;

/// <summary>Pure generator checks; no database needed.</summary>
public sealed class SeedDataGeneratorTests
{
    private const int Count = 10_000;
    private static readonly DateTimeOffset Reference = SeedDataGenerator.DefaultReferenceDate;
    private static readonly SeedData Data = SeedDataGenerator.Generate(Count, SeedDataGenerator.DefaultSeed, Reference);

    [Fact]
    public void Same_inputs_give_identical_data()
    {
        var again = SeedDataGenerator.Generate(Count, SeedDataGenerator.DefaultSeed, Reference);

        Assert.Equal(Data.Requests.Select(Describe), again.Requests.Select(Describe));
        Assert.Equal(Data.History.Select(Describe), again.History.Select(Describe));
    }

    [Fact]
    public void Different_seed_gives_different_data()
    {
        var other = SeedDataGenerator.Generate(Count, SeedDataGenerator.DefaultSeed + 1, Reference);

        Assert.NotEqual(Data.Requests.Select(Describe), other.Requests.Select(Describe));
    }

    [Fact]
    public void Every_history_chain_follows_the_transitions_and_ends_at_the_current_status()
    {
        var historyByRequest = Data.History.ToLookup(h => h.RequestId);

        foreach (var request in Data.Requests)
        {
            var chain = historyByRequest[request.Id].ToList();
            var status = RequestStatus.New;
            var time = request.CreatedAt;
            foreach (var change in chain)
            {
                Assert.Equal(status, change.PreviousStatus);
                Assert.True(StatusTransitions.IsAllowed(change.PreviousStatus, change.NewStatus), $"Request {request.Id}");
                Assert.True(change.ChangedAt >= time && change.ChangedAt < Reference, $"Request {request.Id}");
                status = change.NewStatus;
                time = change.ChangedAt;
            }

            Assert.Equal(request.Status, status);
            Assert.Equal(1 + chain.Count, request.Version);
            Assert.Equal(chain.Count == 0 ? request.CreatedAt : chain[^1].ChangedAt, request.UpdatedAt);
        }
    }

    [Fact]
    public void Ids_are_1_to_count_and_dates_fall_in_the_two_years_before_the_reference()
    {
        Assert.Equal(Enumerable.Range(1, Count), Data.Requests.Select(r => r.Id));
        Assert.All(Data.Requests, r => Assert.InRange(r.CreatedAt, Reference.AddDays(-731), Reference));
        Assert.All(Data.Requests, r => Assert.Equal(TimeSpan.Zero, r.CreatedAt.Offset));
    }

    [Fact]
    public void Distributions_are_uneven_but_plausible()
    {
        double Share(Func<RequestEntity, bool> predicate) => Data.Requests.Count(predicate) / (double)Count;

        Assert.InRange(Share(r => r.Status == RequestStatus.New), 0.17, 0.23);
        Assert.InRange(Share(r => r.Status == RequestStatus.Completed), 0.32, 0.38);
        Assert.InRange(Share(r => r.Priority == RequestPriority.High), 0.17, 0.23);
        Assert.InRange(Share(r => r.AssignedTo is null), 0.08, 0.12);
        Assert.InRange(Share(r => IsHebrew(r.Title)), 0.17, 0.23);

        // Skew: the most common organization appears far more often than the median one.
        var perOrganization = Data.Requests.GroupBy(r => r.OrganizationName).Select(g => g.Count()).OrderDescending().ToList();
        Assert.Equal(300, perOrganization.Count);
        Assert.True(perOrganization[0] > 5 * perOrganization[150]);
        Assert.Contains(Data.Requests, r => IsHebrew(r.OrganizationName));
    }

    [Fact]
    public void Values_fit_the_column_limits()
    {
        Assert.All(Data.Requests, r =>
        {
            Assert.InRange(r.Title.Length, 1, RequestEntityConfiguration.TitleMaxLength);
            Assert.InRange(r.OrganizationName.Length, 1, RequestEntityConfiguration.OrganizationNameMaxLength);
            Assert.True(r.AssignedTo is null || r.AssignedTo.Length <= RequestEntityConfiguration.AssignedToMaxLength);
        });
        Assert.All(Data.History, h => Assert.InRange(h.ChangedBy.Length, 1, RequestEntityConfiguration.AssignedToMaxLength));
    }

    private static bool IsHebrew(string text) => text.Any(c => c is >= '֐' and <= '׿');

    private static string Describe(RequestEntity r) =>
        $"{r.Id}|{r.Title}|{r.OrganizationName}|{r.Status}|{r.Priority}|{r.AssignedTo}|{r.CreatedAt:O}|{r.UpdatedAt:O}|{r.Version}";

    private static string Describe(StatusHistoryEntity h) =>
        $"{h.RequestId}|{h.PreviousStatus}|{h.NewStatus}|{h.ChangedAt:O}|{h.ChangedBy}";
}
