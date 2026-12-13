using System.Security.Claims;

namespace ApexPost.Api.Services;

/// <summary>
/// Object-level authorization for scan data. Scans carry other couriers' GPS positions, notes and recipient signatures, so
/// a courier may only read the scans they made themselves; an Admin reads all.
/// </summary>
public static class ScanVisibility
{
    /// <summary>
    /// The courier id the scans must be restricted to, or <c>null</c> when the caller may see every scan.
    /// A non-admin without a courierId claim gets an empty id, which matches no scan (fail closed).
    /// </summary>
    public static string? RestrictTo(ClaimsPrincipal user) =>
        user.IsInRole("Admin") ? null : user.FindFirst("courierId")?.Value ?? string.Empty;
}
