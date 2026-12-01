using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// Status change use case. Single and bulk updates (T9) share <see cref="ApplyAsync"/>.
/// Order of checks: exists (404) → version matches (409) → transition allowed (422,
/// including "same status") → conditional update in the database (409 if it lost a race).
/// </summary>
public sealed class StatusChangeService(IRequestReader reader, IRequestStatusStore store, TimeProvider time)
{
    public const int ChangedByMaxLength = 100;

    public async Task<StatusChangeOutcome> ChangeStatusAsync(ChangeStatusCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var (newStatus, expectedVersion) = Validate(command);
        return await ApplyAsync(command.RequestId, newStatus, expectedVersion, command.ChangedBy, cancellationToken);
    }

    private static (RequestStatus NewStatus, int ExpectedVersion) Validate(ChangeStatusCommand command)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (command.NewStatus is not { } newStatus || !Enum.IsDefined(newStatus))
        {
            errors["newStatus"] = ["Required: New, InProgress, Waiting or Completed."];
        }

        if (command.ExpectedVersion is not >= 1)
        {
            errors["expectedVersion"] = ["Required: the version you last read (1 or more)."];
        }

        if (string.IsNullOrWhiteSpace(command.ChangedBy) || command.ChangedBy.Length > ChangedByMaxLength)
        {
            errors["changedBy"] = [$"Required: 1 to {ChangedByMaxLength} characters."];
        }

        if (errors.Count > 0)
        {
            throw new ValidationException(errors);
        }

        return (command.NewStatus!.Value, command.ExpectedVersion!.Value);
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
