using RequestsSystem.Core.Domain;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// Write side for status changes, implemented in Infrastructure. Exists because Core may
/// not reference EF Core (CLAUDE.md).
/// </summary>
public interface IRequestStatusStore
{
    /// <summary>
    /// In one transaction: set status, updatedAt and version + 1 only if the row still has
    /// <paramref name="expectedVersion"/>, then insert the history row. The conditional
    /// UPDATE is the real concurrency guarantee.
    /// </summary>
    /// <returns>The new version, or null when no row matched (changed or deleted meanwhile).</returns>
    Task<int?> TryApplyAsync(
        int requestId,
        int expectedVersion,
        RequestStatus previousStatus,
        RequestStatus newStatus,
        string changedBy,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken);
}
