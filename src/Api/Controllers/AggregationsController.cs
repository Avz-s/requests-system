using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Core.Aggregations;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Api.Controllers;

/// <summary>Dashboard counts. Accepts the same filters as the list (no sorting or paging).</summary>
[ApiController]
[Route("api/requests/aggregations")]
[Produces("application/json")]
public sealed class AggregationsController(RequestQueryService queries) : ControllerBase
{
    /// <summary>Count by status, open requests by priority, and the top 10 handlers by open requests.</summary>
    [HttpGet]
    [ProducesResponseType<RequestSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<HttpValidationProblemDetails>(StatusCodes.Status400BadRequest, "application/problem+json")]
    public async Task<ActionResult<RequestSummaryDto>> Get([FromQuery] RequestFilterQuery query, CancellationToken cancellationToken) =>
        Ok(await queries.GetSummaryAsync(query, cancellationToken));
}
