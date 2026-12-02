namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// Result of a bulk change (Q03, partial success): totals per outcome, and one outcome per
/// item in the order sent. Each outcome carries the request as it is now (null for NotFound).
/// </summary>
public sealed record BulkStatusResultDto(
    int Total,
    int Updated,
    int NotFound,
    int Conflicts,
    int InvalidTransitions,
    IReadOnlyList<StatusChangeOutcome> Items)
{
    public static BulkStatusResultDto From(IReadOnlyList<StatusChangeOutcome> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        return new(
            items.Count,
            items.Count(i => i.Kind == StatusChangeOutcomeKind.Updated),
            items.Count(i => i.Kind == StatusChangeOutcomeKind.NotFound),
            items.Count(i => i.Kind == StatusChangeOutcomeKind.Conflict),
            items.Count(i => i.Kind == StatusChangeOutcomeKind.InvalidTransition),
            items);
    }
}
