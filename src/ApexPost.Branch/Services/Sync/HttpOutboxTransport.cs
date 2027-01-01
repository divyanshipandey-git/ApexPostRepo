using System.Net.Http.Headers;
using System.Text;
using ApexPost.Branch.Services.Security;

namespace ApexPost.Branch.Services.Sync;

/// <summary>
/// Sends an outbox request. Every request carries the Idempotency-Key (the entry id) and the X-Device-Id of this install;
/// a status change also carries If-Match. The bearer token is added by <see cref="AuthTokenHandler"/> inside the HttpClient.
/// </summary>
public sealed class HttpOutboxTransport(HttpClient http, TokenStorageService tokens) : IOutboxTransport
{
    private string? _deviceId;

    public async Task<OutboxResponse> SendAsync(OutboxRequest request, CancellationToken cancellationToken)
    {
        _deviceId ??= await tokens.GetOrCreateDeviceIdAsync();

        using var message = new HttpRequestMessage(request.Method, request.Path)
        {
            Content = new StringContent(request.Body, Encoding.UTF8, "application/json"),
        };
        message.Headers.Add("Idempotency-Key", request.IdempotencyKey);
        message.Headers.Add("X-Device-Id", _deviceId);
        if (!string.IsNullOrEmpty(request.IfMatch))
        {
            message.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{request.IfMatch}\""));
        }

        using var response = await http.SendAsync(message, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        return new OutboxResponse(response.StatusCode, body, response.Headers.ETag?.Tag.Trim('"'));
    }
}
