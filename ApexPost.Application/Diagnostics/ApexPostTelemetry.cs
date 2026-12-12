using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ApexPost.Application.Diagnostics;

/// <summary>
/// Custom telemetry of the parcel use cases (Week 6, A5). Only .NET types (System.Diagnostics), so the Application layer has no
/// OpenTelemetry dependency: the hosts subscribe by name (AddSource / AddMeter "ApexPost.*" in ApexPost.Observability).
/// </summary>
public static class ApexPostTelemetry
{
    public const string SourceName = "ApexPost.Parcels";

    /// <summary>Custom spans, for example "ApexPost.UploadScans" around the whole scan upload use case.</summary>
    public static readonly ActivitySource ActivitySource = new(SourceName, "1.0.0");

    private static readonly Meter Meter = new(SourceName, "1.0.0");

    /// <summary>Scans received by the upload endpoint, tagged by outcome (accepted, duplicate, rejected).</summary>
    public static readonly Counter<long> ScansUploaded = Meter.CreateCounter<long>(
        "apexpost.scans.uploaded", unit: "{scan}", description: "Scans received in upload batches, by outcome.");

    /// <summary>How many scans one upload batch stored (accepted scans per batch).</summary>
    public static readonly Histogram<int> ScansPerBatch = Meter.CreateHistogram<int>(
        "apexpost.scans.per_batch", unit: "{scan}", description: "Accepted scans per uploaded batch.");
}
