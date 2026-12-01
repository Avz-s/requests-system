namespace RequestsSystem.Core.Domain;

/// <summary>
/// Request priority. Numeric values follow severity, so sorting by the stored
/// value sorts Low &lt; Medium &lt; High (Q13). Stored as smallint; do not renumber.
/// </summary>
public enum RequestPriority : short
{
    Low = 1,
    Medium = 2,
    High = 3,
}
