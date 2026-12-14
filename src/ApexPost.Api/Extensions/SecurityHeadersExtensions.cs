namespace ApexPost.Api.Extensions;

/// <summary>Security response headers added to every API response (moved out of Program.cs, behaviour unchanged).</summary>
public static class SecurityHeadersExtensions
{
    private const string DefaultCsp = "default-src 'self'; frame-ancestors 'none'";

    // The Swagger UI viewer needs inline scripts and styles
    private const string SwaggerCsp =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; frame-ancestors 'none'";

    public static IApplicationBuilder UseApexPostSecurityHeaders(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            Apply(context);
            await next();
        });

    private static void Apply(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

        // Version 1 is deprecated
        if (context.Request.Path.StartsWithSegments("/api/v1"))
        {
            headers["Deprecation"] = "true";
        }

        headers["Content-Security-Policy"] = ContentSecurityPolicyFor(context.Request.Path);
    }

    private static string ContentSecurityPolicyFor(PathString path) =>
        path.StartsWithSegments("/swagger") ? SwaggerCsp : DefaultCsp;
}
