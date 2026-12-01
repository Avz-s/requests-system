namespace RequestsSystem.Api.Users;

/// <summary>
/// Who is acting (Q04). Today: a name from the X-User-Name header, which is NOT
/// authentication. In production this would come from the token's claims instead,
/// and only this abstraction's implementation would change.
/// </summary>
public interface ICurrentUser
{
    /// <summary>The acting user's display name; throws a 400 validation error if missing or invalid.</summary>
    string Name { get; }
}
