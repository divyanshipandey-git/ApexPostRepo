using ApexPost.Admin.Services;
using Microsoft.AspNetCore.Components;

namespace ApexPost.Admin.Components;

/// <summary>Shared behaviour of protected pages: API access and the "token expired" redirect.</summary>
public abstract class AdminPageBase : ComponentBase
{
    [Inject] protected AdminApi Api { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    /// <summary>
    /// When the API says 401 the JWT is expired or rejected. Sign the admin out and send them to the login page with an
    /// explanation, remembering where they were so they return there after signing in again.
    /// </summary>
    protected bool RedirectIfUnauthorized(ApiProblem? problem)
    {
        if (problem is { IsUnauthorized: true })
        {
            Nav.NavigateTo("/auth/expired?returnUrl=" + Uri.EscapeDataString(Nav.ToBaseRelativePath(Nav.Uri).Insert(0, "/")), forceLoad: true);
            return true;
        }
        return false;
    }
}
