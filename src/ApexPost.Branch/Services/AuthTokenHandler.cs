using System.Net.Http.Headers;

namespace ApexPost.Branch.Services;

/// <summary>Adds the session's JWT to every request the typed client sends.</summary>
public sealed class AuthTokenHandler : DelegatingHandler
{
    private readonly SessionState _session;

    public AuthTokenHandler(SessionState session, HttpMessageHandler innerHandler)
        : base(innerHandler)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var token = _session.Token;
        if (!string.IsNullOrEmpty(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
