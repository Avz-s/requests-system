namespace RequestsSystem.Api.OpenApi;

/// <summary>
/// OpenAPI document at /openapi/v1.json and Swagger UI at /swagger, both only when
/// the `OpenApi:Enabled` setting is true (Docker Compose turns it on for reviewers).
/// </summary>
internal static class OpenApiSetup
{
    public const string EnabledSetting = "OpenApi:Enabled";
    private const string DocumentPath = "/openapi/v1.json";

    public static IServiceCollection AddAppOpenApi(this IServiceCollection services)
    {
        services.AddOpenApi(options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Requests API";
            document.Info.Description =
                "Requests from organizations and employers. Errors are ProblemDetails with a stable `code`.";
            return Task.CompletedTask;
        }));
        return services;
    }

    public static WebApplication UseAppOpenApi(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>(EnabledSetting))
        {
            return app;
        }

        app.MapOpenApi(DocumentPath);
        app.UseSwaggerUI(options =>
        {
            options.SwaggerEndpoint(DocumentPath, "Requests API v1");
            options.RoutePrefix = "swagger";
        });
        return app;
    }
}
