namespace RequestsSystem.Core.Aggregations;

/// <summary>A handler and how many open requests they hold.</summary>
public sealed record AssigneeCountDto(string AssignedTo, int OpenCount);
