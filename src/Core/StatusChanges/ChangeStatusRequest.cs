using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// Body of PATCH /api/requests/{id}/status. Nullable so a missing field is reported
/// as a validation error instead of silently becoming 0 or the first enum value.
/// </summary>
public sealed record ChangeStatusRequest(RequestStatus? NewStatus, int? ExpectedVersion);
