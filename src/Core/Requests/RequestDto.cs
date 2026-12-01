using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.Requests;

/// <summary>
/// A request as returned by the API, in the list and in details. One DTO for both,
/// because they carry the same fields; Version is needed to update the status.
/// </summary>
public sealed record RequestDto(
    int Id,
    string Title,
    string OrganizationName,
    RequestStatus Status,
    RequestPriority Priority,
    string? AssignedTo,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int Version);
