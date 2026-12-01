using System.Diagnostics;

namespace RequestsSystem.Api.Errors;

/// <summary>
/// One error format for the whole API: every error response (thrown exceptions,
/// automatic model validation, 404/405 from routing) is ProblemDetails with a
/// stable `code` and a `traceId` that matches the server logs.
/// </summary>
internal static class ProblemDetailsSetup
{
    public static IServiceCollection AddAppProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails(options => options.CustomizeProblemDetails = context =>
        {
            var problem = context.ProblemDetails;
            problem.Extensions.TryAdd("code", ErrorCodes.ForStatus(problem.Status));
            problem.Extensions.TryAdd("traceId", Activity.Current?.Id ?? context.HttpContext.TraceIdentifier);
        });
        services.AddExceptionHandler<GlobalExceptionHandler>();
        return services;
    }
}
