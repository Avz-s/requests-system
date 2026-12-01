namespace RequestsSystem.Api.Errors;

/// <summary>
/// Stable machine-readable codes in the `code` field of every ProblemDetails.
/// Clients branch on these, not on titles or messages.
/// </summary>
internal static class ErrorCodes
{
    public const string ValidationFailed = "validation_failed";
    public const string NotFound = "not_found";
    public const string MethodNotAllowed = "method_not_allowed";
    public const string Conflict = "conflict";
    public const string UnprocessableEntity = "unprocessable_entity";
    public const string InternalError = "internal_error";

    /// <summary>409: the request changed since the client read it (expectedVersion is stale).</summary>
    public const string VersionConflict = "version_conflict";

    /// <summary>422: the status cannot move to the requested status from where it is now.</summary>
    public const string InvalidTransition = "invalid_transition";

    /// <summary>Default code for a status when the producer did not set a more specific one.</summary>
    public static string ForStatus(int? status) => status switch
    {
        StatusCodes.Status400BadRequest => ValidationFailed,
        StatusCodes.Status404NotFound => NotFound,
        StatusCodes.Status405MethodNotAllowed => MethodNotAllowed,
        StatusCodes.Status409Conflict => Conflict,
        StatusCodes.Status422UnprocessableEntity => UnprocessableEntity,
        null or >= 500 => InternalError,
        _ => $"http_{status}",
    };
}
