using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Core.StatusChanges;

namespace RequestsSystem.Api.Errors;

/// <summary>
/// Maps a status change outcome to HTTP (Q10): 200 with the updated request, 404, 409
/// with the current version and status, or 422 with the statuses that are allowed.
/// </summary>
internal static class ProblemResults
{
    public static ActionResult ToActionResult(this ControllerBase controller, StatusChangeOutcome outcome) => outcome.Kind switch
    {
        StatusChangeOutcomeKind.Updated => controller.Ok(outcome.Request),
        StatusChangeOutcomeKind.NotFound => controller.NotFound(),
        StatusChangeOutcomeKind.Conflict => Problem(
            controller,
            StatusCodes.Status409Conflict,
            ErrorCodes.VersionConflict,
            "The request was changed by someone else.",
            "Reload the request and decide again.",
            outcome),
        _ => Problem(
            controller,
            StatusCodes.Status422UnprocessableEntity,
            ErrorCodes.InvalidTransition,
            "This status change is not allowed.",
            "See allowedTargets for the statuses this request can move to.",
            outcome),
    };

    private static ObjectResult Problem(
        ControllerBase controller, int status, string code, string title, string detail, StatusChangeOutcome outcome)
    {
        var problem = controller.ProblemDetailsFactory.CreateProblemDetails(controller.HttpContext, status, title, detail: detail);
        problem.Extensions["code"] = code;
        if (outcome.Request is { } current)
        {
            problem.Extensions["currentStatus"] = current.Status;
            problem.Extensions["currentVersion"] = current.Version;
            problem.Extensions["allowedTargets"] = outcome.AllowedTargets;
        }

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }
}
