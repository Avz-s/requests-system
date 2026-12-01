namespace RequestsSystem.Core.StatusChanges;

/// <summary>Result of one status change; also the per-item result of a bulk change (T9).</summary>
public enum StatusChangeOutcomeKind
{
    Updated = 1,
    NotFound = 2,
    Conflict = 3,
    InvalidTransition = 4,
}
