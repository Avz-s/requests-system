using System.Globalization;
using RequestsSystem.Core.Domain;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Infrastructure.Seeding;

/// <summary>
/// Deterministic test data (Q06): the same count, seed and reference date always give
/// identical rows. Distributions are deliberately uneven so indexes and plans are
/// tested on realistic skew. History follows StatusTransitions up to each current status.
/// </summary>
public static class SeedDataGenerator
{
    public const int DefaultSeed = 20260101;
    public static readonly DateTimeOffset DefaultReferenceDate = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private const int OrganizationCount = 300;
    private const int HebrewOrganizationCount = 60;
    private const double HebrewTitleShare = 0.2;
    private const double UnassignedShare = 0.1;
    private const double MonthSuffixShare = 0.3;
    private const int MaxWaitingLoops = 2;
    private static readonly TimeSpan CreationWindow = TimeSpan.FromDays(730);

    // Cumulative shares: New 20%, InProgress 30%, Waiting 15%, Completed 35%.
    private static readonly (double Upper, RequestStatus Value)[] StatusShares =
    [
        (0.20, RequestStatus.New), (0.50, RequestStatus.InProgress), (0.65, RequestStatus.Waiting), (1.0, RequestStatus.Completed),
    ];

    // Cumulative shares: Low 30%, Medium 50%, High 20%.
    private static readonly (double Upper, RequestPriority Value)[] PriorityShares =
    [
        (0.30, RequestPriority.Low), (0.80, RequestPriority.Medium), (1.0, RequestPriority.High),
    ];

    public static SeedData Generate(int count, int seed, DateTimeOffset referenceDate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);

#pragma warning disable CA5394 // Test data must be reproducible from a seed; this is not security-related.
        var random = new Random(seed);
#pragma warning restore CA5394
        var organizations = BuildOrganizations(random);
        var organizationWeights = ZipfCumulative(organizations.Length, 0.8);
        var handlerWeights = ZipfCumulative(SeedVocabulary.Handlers.Length, 0.7);

        var requests = new List<RequestEntity>(count);
        var history = new List<StatusHistoryEntity>(count * 2);

        for (var id = 1; id <= count; id++)
        {
            var createdAt = Truncate(referenceDate - (CreationWindow * random.NextDouble()) - TimeSpan.FromMinutes(1));
            var assignedTo = random.NextDouble() < UnassignedShare
                ? null
                : SeedVocabulary.Handlers[Pick(random, handlerWeights)];
            var status = PickShare(random, StatusShares);

            var updatedAt = createdAt;
            var changes = 0;
            var previous = RequestStatus.New;
            foreach (var next in PathTo(status, random))
            {
                // Each change happens some time after the previous one, always before the reference date.
                updatedAt = Truncate(updatedAt + ((referenceDate - updatedAt) * (0.02 + (random.NextDouble() * 0.3))));
                history.Add(new StatusHistoryEntity
                {
                    RequestId = id,
                    PreviousStatus = previous,
                    NewStatus = next,
                    ChangedAt = updatedAt,
                    ChangedBy = assignedTo ?? SeedVocabulary.Handlers[Pick(random, handlerWeights)],
                });
                previous = next;
                changes++;
            }

            requests.Add(new RequestEntity
            {
                Id = id,
                Title = BuildTitle(random),
                OrganizationName = organizations[Pick(random, organizationWeights)],
                Status = status,
                Priority = PickShare(random, PriorityShares),
                AssignedTo = assignedTo,
                CreatedAt = createdAt,
                UpdatedAt = updatedAt,
                Version = 1 + changes,
            });
        }

        return new SeedData(requests, history);
    }

    /// <summary>Statuses after New, in order, ending at <paramref name="target"/>; Waiting may repeat.</summary>
    private static List<RequestStatus> PathTo(RequestStatus target, Random random)
    {
        var path = new List<RequestStatus>();
        if (target == RequestStatus.New)
        {
            return path;
        }

        path.Add(RequestStatus.InProgress);
        var loops = random.Next(MaxWaitingLoops + 1);
        for (var i = 0; i < loops; i++)
        {
            path.Add(RequestStatus.Waiting);
            path.Add(RequestStatus.InProgress);
        }

        if (target != RequestStatus.InProgress)
        {
            path.Add(target);
        }

        return path;
    }

    private static string BuildTitle(Random random)
    {
        if (random.NextDouble() < HebrewTitleShare)
        {
            return string.Format(
                CultureInfo.InvariantCulture,
                SeedVocabulary.HebrewTitleTemplates[random.Next(SeedVocabulary.HebrewTitleTemplates.Length)],
                SeedVocabulary.HebrewTitleSubjects[random.Next(SeedVocabulary.HebrewTitleSubjects.Length)]);
        }

        var title = string.Format(
            CultureInfo.InvariantCulture,
            SeedVocabulary.EnglishTitleTemplates[random.Next(SeedVocabulary.EnglishTitleTemplates.Length)],
            SeedVocabulary.EnglishTitleSubjects[random.Next(SeedVocabulary.EnglishTitleSubjects.Length)]);
        return random.NextDouble() < MonthSuffixShare
            ? $"{title} for {SeedVocabulary.Months[random.Next(SeedVocabulary.Months.Length)]}"
            : title;
    }

    private static string[] BuildOrganizations(Random random)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        while (names.Count < HebrewOrganizationCount)
        {
            names.Add(
                SeedVocabulary.HebrewOrganizationPrefix[random.Next(SeedVocabulary.HebrewOrganizationPrefix.Length)] + " " +
                SeedVocabulary.HebrewOrganizationName[random.Next(SeedVocabulary.HebrewOrganizationName.Length)] +
                SeedVocabulary.HebrewOrganizationSuffix[random.Next(SeedVocabulary.HebrewOrganizationSuffix.Length)]);
        }

        while (names.Count < OrganizationCount)
        {
            names.Add(
                SeedVocabulary.EnglishOrganizationFirst[random.Next(SeedVocabulary.EnglishOrganizationFirst.Length)] + " " +
                SeedVocabulary.EnglishOrganizationSecond[random.Next(SeedVocabulary.EnglishOrganizationSecond.Length)] + " " +
                SeedVocabulary.EnglishOrganizationSuffix[random.Next(SeedVocabulary.EnglishOrganizationSuffix.Length)]);
        }

        // Shuffle so the most frequent organizations are a mix of Hebrew and English.
        var result = names.ToArray();
        random.Shuffle(result);
        return result;
    }

    /// <summary>Cumulative weights where item i has weight 1 / (i + 1)^exponent: a few items are very common.</summary>
    private static double[] ZipfCumulative(int length, double exponent)
    {
        var cumulative = new double[length];
        var total = 0.0;
        for (var i = 0; i < length; i++)
        {
            total += 1.0 / Math.Pow(i + 1, exponent);
            cumulative[i] = total;
        }

        for (var i = 0; i < length; i++)
        {
            cumulative[i] /= total;
        }

        return cumulative;
    }

    private static int Pick(Random random, double[] cumulative)
    {
        var index = Array.BinarySearch(cumulative, random.NextDouble());
        return Math.Min(index >= 0 ? index : ~index, cumulative.Length - 1);
    }

    private static T PickShare<T>(Random random, (double Upper, T Value)[] shares)
    {
        var roll = random.NextDouble();
        foreach (var (upper, value) in shares)
        {
            if (roll < upper)
            {
                return value;
            }
        }

        return shares[^1].Value;
    }

    /// <summary>Whole seconds, so values survive the round trip to PostgreSQL (microsecond precision) unchanged.</summary>
    private static DateTimeOffset Truncate(DateTimeOffset value) =>
        new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), TimeSpan.Zero);
}
