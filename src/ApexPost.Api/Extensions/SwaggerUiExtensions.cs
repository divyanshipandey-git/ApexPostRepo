using Asp.Versioning.ApiExplorer;

namespace ApexPost.Api.Extensions;

/// <summary>Swagger UI viewer for the built-in OpenAPI documents (Development only; moved out of Program.cs).</summary>
public static class SwaggerUiExtensions
{
    public static WebApplication UseApexPostSwaggerUi(this WebApplication app)
    {
        var provider = app.Services.GetRequiredService<IApiVersionDescriptionProvider>();

        app.UseSwaggerUI(options =>
        {
            foreach (var description in provider.ApiVersionDescriptions.OrderByDescending(d => d.ApiVersion))
            {
                options.SwaggerEndpoint($"/openapi/{description.GroupName}.json", Label(description));
            }

            options.RoutePrefix = "swagger";
            options.DisplayRequestDuration();
            options.EnableDeepLinking();
        });

        return app;
    }

    private static string Label(ApiVersionDescription description) =>
        description.IsDeprecated
            ? $"v{description.ApiVersion.MajorVersion} (deprecated)"
            : $"v{description.ApiVersion.MajorVersion}";
}
