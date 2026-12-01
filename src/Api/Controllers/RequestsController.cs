using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Api.Controllers;

/// <summary>Request read endpoints. HTTP only: binding, status codes and response types.</summary>
[ApiController]
[Route("api/requests")]
[Produces("application/json")]
public sealed class RequestsController(RequestQueryService queries) : ControllerBase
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
}
