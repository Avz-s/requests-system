using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Infrastructure.Seeding;

/// <summary>Generated rows: requests with explicit ids, and their history in time order.</summary>
public sealed record SeedData(IReadOnlyList<RequestEntity> Requests, IReadOnlyList<StatusHistoryEntity> History);
