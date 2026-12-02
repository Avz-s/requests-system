using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Api.Errors;
using RequestsSystem.Api.Users;
using RequestsSystem.Core.Requests;
using RequestsSystem.Core.StatusChanges;

namespace RequestsSystem.Api.Controllers;

/// <summary>Request endpoints. HTTP only: binding, status codes and response types.</summary>
[ApiController]
[Route("api/requests")]
[Produces("application/json")]
public sealed partial class RequestsController(
    RequestQueryService queries,
    StatusChangeService statusChanges,
    ICurrentUser currentUser,
    ILogger<RequestsController> logger) : ControllerBase
{
    /// <summary>Filtered, searched, sorted and paged list. All work happens in the database.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<RequestDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<PagedResult<RequestDto>>> List([FromQuery] RequestListQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.ListAsync(query, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<RequestDto>> Get(int id, CancellationToken cancellationToken) =>
        await queries.GetAsync(id, cancellationToken) is { } request ? Ok(request) : NotFound();

    /// <summary>Status changes of one request, oldest first.</summary>
    [HttpGet("{id:int}/history")]
    [ProducesResponseType<IReadOnlyList<StatusHistoryEntryDto>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    public async Task<ActionResult<IReadOnlyList<StatusHistoryEntryDto>>> History(int id, CancellationToken cancellationToken) =>
        await queries.GetHistoryAsync(id, cancellationToken) is { } history ? Ok(history) : NotFound();

    /// <summary>
    /// Change the status. Send the version you last read; if the request changed since,
    /// the answer is 409 and nothing is written. Requires the X-User-Name header
    /// (percent-encoded UTF-8), recorded as ChangedBy in the history.
    /// </summary>
    [HttpPatch("{id:int}/status")]
    [Consumes("application/json")]
    [ProducesResponseType<RequestDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    public async Task<ActionResult> ChangeStatus(
        int id,
        [FromHeader(Name = HeaderCurrentUser.HeaderName)] string? userName,
        [FromBody] ChangeStatusRequest body,
        CancellationToken cancellationToken)
    {
        // `userName` is declared only so OpenAPI documents the header; ICurrentUser decodes and validates it.
        _ = userName;
        var outcome = await statusChanges.ChangeStatusAsync(
            new ChangeStatusCommand(id, body.NewStatus, body.ExpectedVersion, currentUser.Name),
            cancellationToken);
        LogOutcome(logger, id, outcome.Kind);
        return this.ToActionResult(outcome);
    }

    /// <summary>
    /// Change up to 100 requests to one status, each with the version you last read. Partial
    /// success: every item is applied on its own, and the answer is 200 with an outcome per item
    /// (Updated, NotFound, Conflict, InvalidTransition) plus totals. An invalid body is 400 and
    /// changes nothing. Requires the X-User-Name header (percent-encoded UTF-8).
    /// </summary>
    [HttpPost("bulk-status")]
    [Consumes("application/json")]
    [ProducesResponseType<BulkStatusResultDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<BulkStatusResultDto>> ChangeStatusBulk(
        [FromHeader(Name = HeaderCurrentUser.HeaderName)] string? userName,
        [FromBody] BulkStatusRequest body,
        CancellationToken cancellationToken)
    {
        _ = userName; // for OpenAPI only, as above
        var result = await statusChanges.ChangeStatusBulkAsync(body, currentUser.Name, cancellationToken);
        LogBulkOutcome(logger, result.Total, result.Updated, result.NotFound, result.Conflicts, result.InvalidTransitions);
        return Ok(result);
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Status change for request {RequestId}: {Outcome}")]
    private static partial void LogOutcome(ILogger logger, int requestId, StatusChangeOutcomeKind outcome);

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Bulk status change of {Total} requests: {Updated} updated, {NotFound} not found, {Conflicts} conflicts, {InvalidTransitions} invalid transitions")]
    private static partial void LogBulkOutcome(ILogger logger, int total, int updated, int notFound, int conflicts, int invalidTransitions);
}
