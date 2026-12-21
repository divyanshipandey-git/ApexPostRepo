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
    public static Api.IApexPostClient Create(Uri baseAddress, SessionState session)
    {
        var http = new HttpClient(new AuthTokenHandler(session, new HttpClientHandler()))
        {
            BaseAddress = baseAddress,
            Timeout = TimeSpan.FromSeconds(AppConstants.ApiTimeoutSeconds),
        };
        http.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        return new Api.ApexPostClient(http);
    }
}
