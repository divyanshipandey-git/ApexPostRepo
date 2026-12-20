using System.Text.Json;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// Reads the unverified payload of the API's JWT to show the user name and role and to know the expiry.
/// The API validates the signature on every call; the app never relies on this for security.
/// </summary>
public static class JwtReader
{
    private const string RoleUri = "http://schemas.microsoft.com/ws/2008/06/identity/claims/role";

    public static SessionInfo? TryRead(string? jwt)
    {
        if (string.IsNullOrWhiteSpace(jwt))
        {
            return null;
        }

        var parts = jwt.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(Base64UrlDecode(parts[1]));
            var root = document.RootElement;
            if (!root.TryGetProperty("exp", out var exp))
            {
                return null;
            }

            return new SessionInfo
            {
                UserName = Read(root, "sub") ?? Read(root, "courierId") ?? "unknown",
                Role = Read(root, "role") ?? Read(root, RoleUri) ?? string.Empty,
                ExpiresAtUtc = DateTimeOffset.FromUnixTimeSeconds(exp.GetInt64()),
            };
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string? Read(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value)
            ? (value.ValueKind == JsonValueKind.Array ? value[0].GetString() : value.GetString())
            : null;

    private static byte[] Base64UrlDecode(string value)
    {
        var s = value.Replace('-', '+').Replace('_', '/');
        s = s.PadRight(s.Length + (4 - (s.Length % 4)) % 4, '=');
        return Convert.FromBase64String(s);
    }
}
