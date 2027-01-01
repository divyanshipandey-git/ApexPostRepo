using ApexPost.Branch.Helpers;
using Api = ApexPost.Client;

namespace ApexPost.Branch.Services;

/// <summary>
/// Builds the Week 4 typed client once, at start-up, from the platform's base address. The <see cref="HttpClient"/> behind it
/// lives as long as the app (one shared instance is the normal way to use HttpClient) and gets the session's JWT from
/// <see cref="AuthTokenHandler"/>. The data service receives the finished client, so it holds no HTTP types at all.
/// </summary>
public static class ApiClientFactory
{
    public static Api.IApexPostClient Create(Uri baseAddress, SessionState session) =>
        CreateClient(CreateHttpClient(baseAddress, session, null));

    public static Api.IApexPostClient CreateClient(HttpClient http) => new Api.ApexPostClient(http);

    /// <summary>
    /// One HttpClient with the session's token on every request. When a version store is given, the ETag of each shipment GET is copied
    /// into it (the typed client hides response headers).
    /// </summary>
    public static HttpClient CreateHttpClient(Uri baseAddress, SessionState session, ShipmentVersionStore? versions)
    {
        HttpMessageHandler inner = new HttpClientHandler();
        if (versions is not null)
        {
            inner = new VersionCaptureHandler(versions, inner);
        }

        var http = new HttpClient(new AuthTokenHandler(session, inner))
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(AppConstants.ApiTimeoutSeconds),
        };
        http.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        return http;
    }
}
