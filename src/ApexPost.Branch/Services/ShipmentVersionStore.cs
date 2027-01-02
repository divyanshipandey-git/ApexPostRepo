using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace ApexPost.Branch.Services;

/// <summary>
/// Remembers the ETag (the shipment version) the API sent with the last GET of each shipment. The typed client hides response
/// headers, so <see cref="VersionCaptureHandler"/> copies them here and the offline data service saves them with the cached shipment.
/// </summary>
public sealed class ShipmentVersionStore
{
    private readonly ConcurrentDictionary<string, string> _versions = new(StringComparer.OrdinalIgnoreCase);

    public void Set(string trackingNumber, string version) => _versions[trackingNumber] = version;

    public string? Take(string trackingNumber) => _versions.TryRemove(trackingNumber, out var version) ? version : null;
}

/// <summary>Copies the ETag of a shipment GET into the <see cref="ShipmentVersionStore"/>.</summary>
public sealed partial class VersionCaptureHandler(ShipmentVersionStore store, HttpMessageHandler inner) : DelegatingHandler(inner)
{
    [GeneratedRegex(@"/api/v\d+/shipments/(?<tn>APX-\d{8})/?$", RegexOptions.IgnoreCase)]
    private static partial Regex ShipmentPath();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await base.SendAsync(request, cancellationToken);
        if (request.Method == HttpMethod.Get && response.Headers.ETag is { } etag
            && request.RequestUri is { } uri && ShipmentPath().Match(uri.AbsolutePath) is { Success: true } match)
        {
            store.Set(match.Groups["tn"].Value, etag.Tag.Trim('"'));
        }

        return response;
    }
}
