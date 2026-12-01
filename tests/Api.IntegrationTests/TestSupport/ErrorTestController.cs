using Microsoft.AspNetCore.Mvc;
using RequestsSystem.Core.Validation;

namespace RequestsSystem.Api.IntegrationTests.TestSupport;

/// <summary>Test-only endpoints that trigger each kind of error. Not part of the API.</summary>
[ApiController]
[Route("test/errors")]
[System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822:Mark members as static", Justification = "MVC actions must be instance methods.")]
public sealed class ErrorTestController : ControllerBase
{
    public const string SecretMessage = "secret-exception-detail";

    [HttpGet("unhandled")]
    public IActionResult Unhandled([FromQuery] string? search) =>
        throw new InvalidOperationException(SecretMessage);

    [HttpGet("validation")]
    public IActionResult Validation() =>
        throw new ValidationException(new Dictionary<string, string[]>
        {
            ["pageSize"] = ["Page size must be between 1 and 100."],
        });

    [HttpGet("binding")]
    public IActionResult Binding([FromQuery] int number) => Ok(number);
}
