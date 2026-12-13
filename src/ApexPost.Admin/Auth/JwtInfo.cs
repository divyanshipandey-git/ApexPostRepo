using System.Text;
using System.Text.Json;

namespace ApexPost.Admin.Auth;

/// <summary>
/// Reads the (unverified) payload of the API's JWT. The admin panel never trusts this for security decisions about
/// the API: the API validates the signature on every call. The panel only needs the expiry and role to build its own
/// session cookie and to redirect early.
/// </summary>
public sealed record JwtInfo(string Subject, string Role, DateTimeOffset ExpiresAt)
{
    private const string RoleUri = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

    public static JwtInfo? TryRead(string? jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt)) return null;
        var parts = jwt.Split('.');
        if (parts.Length != 3) return null;
        try
        {
            using var doc = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = doc.RootElement;
            if (!root.TryGetProperty("exp", out var exp)) return null;
            var role = Read(root, "role") ?? Read(root, RoleUri) ?? string.Empty;
            var sub = Read(root, "sub") ?? Read(root, "courierId") ?? "unknown";
            return new JwtInfo(sub, role, DateTimeOffset.FromUnixTimeSeconds(exp.GetInt64()));
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string? Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) ? (v.ValueKind == JsonValueKind.Array ? v[0].GetString() : v.GetString()) : null;

    private static byte[] Base64UrlDecode(string value)
    {
        var s = value.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - s.Length % 4) % 4, '=');
        return Convert.FromBase64String(s);
    }

    public bool IsExpired(TimeProvider clock) => ExpiresAt <= clock.GetUtcNow();
}
