using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Aggregations;

public sealed record StatusCountDto(RequestStatus Status, int Count);
