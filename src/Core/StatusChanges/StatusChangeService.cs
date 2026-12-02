using RequestsSystem.Core.Caching;
using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// Status change use case. Single and bulk updates share <see cref="ApplyAsync"/>.
/// Order of checks: exists (404) → version matches (409) → transition allowed (422,
/// including "same status") → conditional update in the database (409 if it lost a race).
/// </summary>
public sealed class StatusChangeService(IRequestReader reader, IRequestStatusStore store, SummaryCache summaryCache, TimeProvider time)
{
    public const int ChangedByMaxLength = 100;
    public const int MaxBulkItems = 100;

    private const string VersionMessage = "Required: the version you last read (1 or more).";

    public async Task<StatusChangeOutcome> ChangeStatusAsync(ChangeStatusCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        CheckNewStatus(errors, command.NewStatus);
        if (command.ExpectedVersion is not >= 1)
        {
            errors["expectedVersion"] = [VersionMessage];
        }

        CheckChangedBy(errors, command.ChangedBy);
        ThrowIfAny(errors);

        var outcome = await ApplyAsync(command.RequestId, command.NewStatus!.Value, command.ExpectedVersion!.Value, command.ChangedBy, cancellationToken);
        if (outcome.Kind == StatusChangeOutcomeKind.Updated)
        {
            // Updated means the transaction committed; only now may the cached totals go.
            await summaryCache.RemoveAsync();
        }

        return outcome;
    }

    /// <summary>
    /// Bulk change (Q03): the whole body is validated first (400, nothing written); then each
    /// item goes through the same logic as a single change, in the order sent, each in its own
    /// transaction. One item's failure does not undo or stop the others.
    /// </summary>
    public async Task<BulkStatusResultDto> ChangeStatusBulkAsync(BulkStatusRequest request, string changedBy, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var items = ValidateBulk(request, changedBy);
        var newStatus = request.NewStatus!.Value;

        var outcomes = new List<StatusChangeOutcome>(items.Count);
        try
        {
            foreach (var (id, expectedVersion) in items)
            {
                outcomes.Add(await ApplyAsync(id, newStatus, expectedVersion, changedBy, cancellationToken));
            }
        }
        finally
        {
            // Once per call, after the committed items; also when the call stops midway
            // (e.g. cancelled), because the items before that point are already saved.
            if (outcomes.Exists(o => o.Kind == StatusChangeOutcomeKind.Updated))
            {
                await summaryCache.RemoveAsync();
            }
        }

        return BulkStatusResultDto.From(outcomes);
    }

    private static List<(int Id, int ExpectedVersion)> ValidateBulk(BulkStatusRequest request, string changedBy)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        CheckNewStatus(errors, request.NewStatus);
        CheckChangedBy(errors, changedBy);

        var items = new List<(int, int)>();
        if (request.Items is not { Count: >= 1 and <= MaxBulkItems } sent)
        {
            errors["items"] = [$"Required: 1 to {MaxBulkItems} items."];
            ThrowIfAny(errors);
            return items;
        }

        for (var i = 0; i < sent.Count; i++)
        {
            if (sent[i] is not { } item)
            {
                errors[$"items[{i}]"] = ["Required: { id, expectedVersion }."];
                continue;
            }

            if (item.Id is not >= 1)
            {
                errors[$"items[{i}].id"] = ["Required: a request id (1 or more)."];
            }

            if (item.ExpectedVersion is not >= 1)
            {
                errors[$"items[{i}].expectedVersion"] = [VersionMessage];
            }

            if (item is { Id: { } id, ExpectedVersion: { } version })
            {
                items.Add((id, version));
            }
        }

        // One request twice in one call has no single meaning (which version wins?), so it is rejected.
        var duplicates = items.GroupBy(x => x.Item1).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        if (duplicates.Count > 0)
        {
            errors["items"] = [$"Each request may appear once. Repeated ids: {string.Join(", ", duplicates)}."];
        }

        ThrowIfAny(errors);
        return items;
    }

    private static void CheckNewStatus(Dictionary<string, string[]> errors, RequestStatus? newStatus)
    {
        if (newStatus is not { } value || !Enum.IsDefined(value))
        {
            errors["newStatus"] = ["Required: New, InProgress, Waiting or Completed."];
        }
    }

    private static void CheckChangedBy(Dictionary<string, string[]> errors, string? changedBy)
    {
        if (string.IsNullOrWhiteSpace(changedBy) || changedBy.Length > ChangedByMaxLength)
        {
            errors["changedBy"] = [$"Required: 1 to {ChangedByMaxLength} characters."];
        }
    }

    private static void ThrowIfAny(Dictionary<string, string[]> errors)
    {
        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }
    }

    private async Task<StatusChangeOutcome> ApplyAsync(
        int requestId, RequestStatus newStatus, int expectedVersion, string changedBy, CancellationToken cancellationToken)
    {
        var current = await reader.GetAsync(requestId, cancellationToken);
        if (current is null)
        {
            return StatusChangeOutcome.NotFound(requestId);
        }

        // Fails early for a stale client; the conditional UPDATE below is the real guarantee.
        if (current.Version != expectedVersion)
        {
            return StatusChangeOutcome.Conflict(requestId, current);
        }

        if (!StatusTransitions.IsAllowed(current.Status, newStatus))
        {
            return StatusChangeOutcome.InvalidTransition(current);
        }

        var changedAt = ToDatabasePrecision(time.GetUtcNow());
        var newVersion = await store.TryApplyAsync(
            requestId, expectedVersion, current.Status, newStatus, changedBy, changedAt, cancellationToken);

        if (newVersion is null)
        {
            // Another change won the race between our read and our update.
            return StatusChangeOutcome.Conflict(requestId, await reader.GetAsync(requestId, cancellationToken));
        }

        return StatusChangeOutcome.Updated(current with { Status = newStatus, UpdatedAt = changedAt, Version = newVersion.Value });
    }

    /// <summary>PostgreSQL keeps microseconds; trim so the returned value equals what a later GET returns.</summary>
    private static DateTimeOffset ToDatabasePrecision(DateTimeOffset value) =>
        new(value.UtcTicks - (value.UtcTicks % 10), TimeSpan.Zero);
}
