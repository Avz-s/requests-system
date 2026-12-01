using RequestsSystem.Core.Domain;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Core.StatusChanges;

/// <summary>
/// What happened to one status change. <see cref="Request"/> is the request after the
/// change (Updated) or as it is now (Conflict, InvalidTransition), so the client can
/// show the current state without another call. Null only for NotFound, or for a
/// Conflict where the request disappeared in the meantime.
/// </summary>
public sealed record StatusChangeOutcome(int RequestId, StatusChangeOutcomeKind Kind, RequestDto? Request)
{
    public static StatusChangeOutcome Updated(RequestDto request) => new(request.Id, StatusChangeOutcomeKind.Updated, request);

    public static StatusChangeOutcome NotFound(int requestId) => new(requestId, StatusChangeOutcomeKind.NotFound, null);

    public static StatusChangeOutcome Conflict(int requestId, RequestDto? current) => new(requestId, StatusChangeOutcomeKind.Conflict, current);

    public static StatusChangeOutcome InvalidTransition(RequestDto current) => new(current.Id, StatusChangeOutcomeKind.InvalidTransition, current);

    /// <summary>Statuses the request may move to from its current status (empty when unknown).</summary>
    public IReadOnlyList<RequestStatus> AllowedTargets =>
        Request is null ? [] : StatusTransitions.AllowedTargets(Request.Status);
}
