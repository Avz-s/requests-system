using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Requests;

/// <summary>One status change of a request (brief §3).</summary>
public sealed record StatusHistoryEntryDto(
    long Id,
    RequestStatus PreviousStatus,
    RequestStatus NewStatus,
    DateTimeOffset ChangedAt,
    string ChangedBy);
