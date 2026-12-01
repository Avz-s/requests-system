using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Aggregations;

public sealed record PriorityCountDto(RequestPriority Priority, int Count);
