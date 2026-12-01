namespace RequestsSystem.Infrastructure.Seeding;

/// <summary>What a seed run did. Counts only; never row contents.</summary>
public sealed record SeedOutcome(bool Skipped, int Requests, int HistoryRows, TimeSpan Duration);
