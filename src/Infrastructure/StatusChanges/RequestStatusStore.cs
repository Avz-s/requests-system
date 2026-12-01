using Microsoft.EntityFrameworkCore;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.StatusChanges;
using RequestsSystem.Infrastructure.Persistence;

namespace RequestsSystem.Infrastructure.StatusChanges;

/// <summary>
/// Conditional update plus history row in one transaction.
/// Two clients with the same expected version: under READ COMMITTED the second UPDATE
/// waits for the first to commit, re-checks `version = @expected`, matches 0 rows and
/// returns null, so exactly one change and one history row are written.
/// </summary>
internal sealed class RequestStatusStore(RequestsDbContext db) : IRequestStatusStore
{
    public async Task<int?> TryApplyAsync(
        int requestId,
        int expectedVersion,
        RequestStatus previousStatus,
        RequestStatus newStatus,
        string changedBy,
        DateTimeOffset changedAt,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var updated = await db.Requests
            .Where(r => r.Id == requestId && r.Version == expectedVersion)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(r => r.Status, newStatus)
                    .SetProperty(r => r.UpdatedAt, changedAt)
                    .SetProperty(r => r.Version, r => r.Version + 1),
                cancellationToken);

        if (updated == 0)
        {
            return null; // Disposing the transaction rolls it back.
        }

        db.StatusHistory.Add(new StatusHistoryEntity
        {
            RequestId = requestId,
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ChangedAt = changedAt,
            ChangedBy = changedBy,
        });
        await db.SaveChangesAsync(cancellationToken);

        // Once both writes succeeded, finish the commit even if the client disconnects now.
        await transaction.CommitAsync(CancellationToken.None);
        return expectedVersion + 1;
    }
}
