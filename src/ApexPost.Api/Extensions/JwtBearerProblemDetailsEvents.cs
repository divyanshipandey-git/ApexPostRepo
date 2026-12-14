using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Extensions;

/// <summary>
/// JWT bearer events: tokens are accepted from the Authorization header only (no query-string tokens in any environment),
/// and 401 and 403 are returned as RFC 9457 problem details like every other error.
/// </summary>
public static class JwtBearerProblemDetailsEvents
{
    public static JwtBearerEvents Create() => new()
    {
        OnChallenge = OnChallengeAsync,
        OnForbidden = OnForbiddenAsync
    };

    private static async Task OnChallengeAsync(JwtBearerChallengeContext context)
    {
        context.HandleResponse();

        var http = context.HttpContext;
        var hasFailure = context.AuthenticateFailure is not null;
        http.Response.StatusCode = StatusCodes.Status401Unauthorized;
        http.Response.Headers.WWWAuthenticate = hasFailure ? "Bearer error=\"invalid_token\"" : "Bearer";

        await WriteProblemAsync(http, new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = "Unauthorized",
            Detail = hasFailure
                ? "The Bearer token is invalid or has expired."
                : "Authentication is required. Send a valid Bearer token.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.2"
        });
    }

    private static async Task OnForbiddenAsync(ForbiddenContext context)
    {
        var http = context.HttpContext;
        http.Response.StatusCode = StatusCodes.Status403Forbidden;

        await WriteProblemAsync(http, new ProblemDetails
        {
            Status = StatusCodes.Status403Forbidden,
            Title = "Forbidden",
            Detail = "Your token does not allow this operation.",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.5.4"
        });
    }

    private static async Task WriteProblemAsync(HttpContext http, ProblemDetails problem) =>
        await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = problem
        });
}
