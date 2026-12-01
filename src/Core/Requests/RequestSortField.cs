namespace RequestsSystem.Core.Requests;

/// <summary>Whitelisted sort fields (Q13). Every sort adds `id` as a tie-breaker.</summary>
public enum RequestSortField
{
    CreatedAt = 1,
    UpdatedAt = 2,
    Priority = 3,
    Status = 4,
    Title = 5,
}
