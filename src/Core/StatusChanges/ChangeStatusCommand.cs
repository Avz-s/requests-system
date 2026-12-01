using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>One status change: which request, the version the client saw, the target status, and who acts.</summary>
public sealed record ChangeStatusCommand(int RequestId, RequestStatus? NewStatus, int? ExpectedVersion, string ChangedBy);
