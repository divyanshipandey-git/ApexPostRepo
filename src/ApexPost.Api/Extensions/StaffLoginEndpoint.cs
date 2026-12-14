using ApexPost.Api.DTOs;
using ApexPost.Api.Services;
using ApexPost.Application.Services.Staff;
using ApexPost.Domain.Entities;
using Microsoft.AspNetCore.Mvc;

namespace ApexPost.Api.Extensions;

/// <summary>
/// <c>POST /auth/login</c>: staff e-mail + password, checked against the staff table with the same PBKDF2 hasher the counter
/// web app uses. Only active Administrators receive an <c>Admin</c> token. Every failure returns the same 401 so the response
/// does not reveal whether the e-mail exists, the password was wrong, or the account is not an administrator.
/// The endpoint is rate limited per client address (policy <c>login</c>) against password guessing.
/// </summary>
public static class StaffLoginEndpoint
{
    public const string RateLimitPolicy = "login";
    public const int TokenLifetimeSeconds = 28800;

    public static IEndpointRouteBuilder MapStaffLoginEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/login", LoginAsync)
            .WithName("StaffLogin")
            .WithSummary("Administrator sign-in")
            .WithDescription("E-mail and password of an active Administrator. Returns a JWT with role Admin.")
            .Produces<TokenResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status429TooManyRequests)
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);
        return app;
    }

    public static async Task<IResult> LoginAsync(
        [FromBody] StaffLoginRequest request,
        StaffAuthenticationService authentication,
        ITokenService tokens,
        ILogger<StaffLoginRequest> log,
        CancellationToken cancellationToken)
    {
        var staff = await authentication.AuthenticateAsync(request.Email, request.Password, cancellationToken);
        if (staff is null || staff.Role != StaffRole.Administrator)
        {
            // Neither the e-mail nor the password is logged.
            log.LogInformation("Administrator sign-in rejected");
            return Results.Problem(
                title: "Unauthorized",
                detail: "Invalid e-mail or password.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var staffId = staff.Id;
        log.LogInformation("Administrator {StaffId} signed in", staffId);
        return Results.Ok(new TokenResponse { AccessToken = tokens.IssueToken(staff.Id, "Admin"), ExpiresIn = TokenLifetimeSeconds });
    }
}
