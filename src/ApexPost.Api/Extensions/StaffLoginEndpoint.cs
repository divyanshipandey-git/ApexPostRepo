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
/// The endpoint is rate limited per client address (policy <c>login</c>) and an e-mail is locked for 15 minutes after 5 failed
/// sign-ins (<see cref="LoginLockout"/>) against password guessing.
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
            .ProducesProblem(StatusCodes.Status429TooManyRequests) // rate limit, or account temporarily locked
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicy);
        return app;
    }

    public static async Task<IResult> LoginAsync(
        [FromBody] StaffLoginRequest request,
        StaffAuthenticationService authentication,
        ITokenService tokens,
        LoginLockout lockout,
        HttpResponse response,
        ILogger<StaffLoginRequest> log,
        CancellationToken cancellationToken)
    {
        if (lockout.RemainingLock(request.Email) is { } locked)
        {
            response.Headers.RetryAfter = ((int)Math.Ceiling(locked.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
            log.LogWarning("Administrator sign-in refused: too many failed attempts, account temporarily locked");
            return Results.Problem(
                title: "Too many failed sign-ins",
                detail: "Too many failed sign-ins. Try again later.",
                statusCode: StatusCodes.Status429TooManyRequests);
        }

        var staff = await authentication.AuthenticateAsync(request.Email, request.Password, cancellationToken);
        if (staff is null || staff.Role != StaffRole.Administrator)
        {
            lockout.RecordFailure(request.Email);
            // Neither the e-mail nor the password is logged.
            log.LogInformation("Administrator sign-in rejected");
            return Results.Problem(
                title: "Unauthorized",
                detail: "Invalid e-mail or password.",
                statusCode: StatusCodes.Status401Unauthorized);
        }

        lockout.RecordSuccess(request.Email);
        var staffId = staff.Id;
        log.LogInformation("Administrator {StaffId} signed in", staffId);
        return Results.Ok(new TokenResponse { AccessToken = tokens.IssueToken(staff.Id, "Admin"), ExpiresIn = TokenLifetimeSeconds });
    }
}
