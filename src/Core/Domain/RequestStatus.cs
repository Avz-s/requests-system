namespace RequestsSystem.Core.Domain;

/// <summary>
/// Request status. Numeric values follow the workflow order, which is also the
/// sort order (Q13a). Stored as smallint; do not renumber.
/// </summary>
public enum RequestStatus : short
{
    New = 1,
    InProgress = 2,
    Waiting = 3,
    Completed = 4,
}
