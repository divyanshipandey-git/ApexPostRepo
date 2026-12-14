using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Admin.Auth;

/// <summary>
/// Login / logout are plain HTTP endpoints (not components) because signing in changes cookies, which needs a real
/// response. Antiforgery is validated automatically for the form posts.
/// </summary>
public static class AuthEndpoints
{
    public const string AdminRole = "Admin";

    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", LoginAsync).AllowAnonymous();
        app.MapPost("/auth/logout", async (HttpContext ctx) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect("/login?reason=signedout");
        });
        // Used when the API answers 401 (token expired / rejected): drop the session and explain why on the login page.
        app.MapGet("/auth/expired", async (HttpContext ctx, [FromQuery] string? returnUrl) =>
        {
            await ctx.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return Results.Redirect($"/login?reason=expired&returnUrl={Uri.EscapeDataString(SafeReturnUrl(returnUrl))}");
        }).AllowAnonymous();
        return app;
    }

    internal static async Task<IResult> LoginAsync(
        [FromForm] string? email, [FromForm] string? password, [FromForm] string? returnUrl,
        IHttpClientFactory factory, IConfiguration config, TimeProvider clock, HttpContext ctx, ILogger<Program> log)
    {
        var target = SafeReturnUrl(returnUrl);
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
            return Results.Redirect($"/login?reason=missing&returnUrl={Uri.EscapeDataString(target)}");

        HttpResponseMessage response;
        try
        {
            using var http = factory.CreateClient("api-auth");
            // The API checks the e-mail and password against the staff table and only issues an Admin token to administrators.
            response = await http.PostAsJsonAsync("auth/login", new { email = email.Trim(), password }, ctx.RequestAborted);
        }
        catch (HttpRequestException ex)
        {
            log.LogWarning(ex, "API unreachable during admin login");
            return Results.Redirect("/login?reason=unreachable");
        }

        using (response)
        {
            if (response.StatusCode == System.Net.HttpStatusCode.TooManyRequests)
                return Results.Redirect("/login?reason=throttled");
            if (!response.IsSuccessStatusCode)
            {
                log.LogInformation("Admin login rejected by the API with status {StatusCode}", (int)response.StatusCode);
                return Results.Redirect($"/login?reason=denied&returnUrl={Uri.EscapeDataString(target)}");
            }

            var body = await response.Content.ReadFromJsonAsync<TokenBody>(ctx.RequestAborted);
            var info = JwtInfo.TryRead(body?.AccessToken);
            if (body is null || info is null || !string.Equals(info.Role, AdminRole, StringComparison.OrdinalIgnoreCase) || info.IsExpired(clock))
                return Results.Redirect("/login?reason=denied");

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.Name, info.Subject), new Claim(ClaimTypes.Role, info.Role)],
                CookieAuthenticationDefaults.AuthenticationScheme);
            var props = new AuthenticationProperties { IsPersistent = false, ExpiresUtc = info.ExpiresAt };
            props.StoreTokens([new AuthenticationToken { Name = "access_token", Value = body.AccessToken }]);
            await ctx.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity), props);
            log.LogInformation("Admin {AdminId} signed in; token expires {ExpiresAt}", info.Subject, info.ExpiresAt);
            return Results.Redirect(target);
        }
    }

    /// <summary>Only local paths are allowed as a post-login target (prevents open redirects).</summary>
    public static string SafeReturnUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url.StartsWith('/') && !url.StartsWith("//", StringComparison.Ordinal) && !url.StartsWith("/\\", StringComparison.Ordinal)
            ? url : "/";

    private sealed record TokenBody([property: JsonPropertyName("access_token")] string AccessToken);
}
