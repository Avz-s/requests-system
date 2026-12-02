using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>Body of a bulk status change (Q03): one target status for 1 to 100 distinct requests.</summary>
public sealed record BulkStatusRequest(RequestStatus? NewStatus, IReadOnlyList<BulkStatusItem?>? Items);
