using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ApexPost.Api.Observability;

/// <summary>Custom spans and metrics of the API. The name must equal the service name registered in OpenTelemetry.</summary>
public static class ApexTelemetry
{
    public const string Name = "ApexPost.Api";

    public static readonly ActivitySource Source = new(Name);
    private static readonly Meter Meter = new(Name);

    /// <summary>Scans stored per upload, by outcome (accepted | duplicate | rejected).</summary>
    public static readonly Counter<long> ScansUploaded = Meter.CreateCounter<long>(
        "apexpost.scans.uploaded", unit: "{scan}", description: "Scans processed by the upload endpoint, by outcome.");

    /// <summary>Number of scans in each upload batch.</summary>
    public static readonly Histogram<int> BatchSize = Meter.CreateHistogram<int>(
        "apexpost.scans.batch_size", unit: "{scan}", description: "Number of scans per upload batch.");
}
