using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Core.Requests;

namespace RequestsSystem.Api.Controllers;

/// <summary>Values for the filter dropdowns (handlers and organizations that appear in requests).</summary>
[ApiController]
[Route("api/lookups")]
[Produces("application/json")]
public sealed class LookupsController(RequestQueryService queries) : ControllerBase
{
    [HttpGet("assignees")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> Assignees(CancellationToken cancellationToken) =>
        Ok(await queries.GetAssigneesAsync(cancellationToken));

    [HttpGet("organizations")]
    [ProducesResponseType<IReadOnlyList<string>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<string>>> Organizations(CancellationToken cancellationToken) =>
        Ok(await queries.GetOrganizationsAsync(cancellationToken));
}
