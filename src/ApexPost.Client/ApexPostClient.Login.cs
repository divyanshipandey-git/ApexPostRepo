using System.Net.Http.Json;
using System.Text.Json.Serialization;

namespace ApexPost.Client;

/// <summary>
/// Hand-written part of the typed client: the staff sign-in. The generated contract (contracts/v2.json) describes
/// /api/v2/... only, so <c>POST /auth/login</c> is not in the generated code. It lives here, beside it, so that callers
/// use one client for every call and no page, ViewModel or service needs its own <see cref="HttpClient"/>.
/// </summary>
public partial interface IApexPostClient
{
    /// <summary>Signs in with an e-mail and password and returns the JWT access token.</summary>
    /// <exception cref="ApiException">The API answered with a status other than 200 (for example 401 or 429).</exception>
    Task<string> LoginAsync(string email, string password, CancellationToken cancellationToken = default);
}

public partial class ApexPostClient
{
    /// <inheritdoc />
    public async Task<string> LoginAsync(string email, string password, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(password);

        using var response = await _httpClient.PostAsJsonAsync("auth/login", new { email, password }, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            // Same exception type the generated methods throw, so existing error handling covers sign-in too.
            throw new ApiException("Sign-in failed", (int)response.StatusCode, body, new Dictionary<string, IEnumerable<string>>(), null);
        }

        var token = System.Text.Json.JsonSerializer.Deserialize<LoginTokenBody>(body)?.AccessToken;
        return string.IsNullOrWhiteSpace(token)
            ? throw new ApiException("The sign-in answer contained no token.", 200, body, new Dictionary<string, IEnumerable<string>>(), null)
            : token;
    }

    private sealed record LoginTokenBody([property: JsonPropertyName("access_token")] string? AccessToken);
}
