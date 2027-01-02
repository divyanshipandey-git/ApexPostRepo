using ApexPost.Branch.Models;
using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>The intakes collection: what the counter staff recorded for each received parcel. The photo itself is a file, not a document.</summary>
public sealed class IntakeRepository(CouchbaseDatabase database)
{
    private Collection Collection => database.Intakes;

    /// <summary>A second receive of the same shipment replaces the first (same document id).</summary>
    public void Save(IntakeRecord r) =>
        Collection.Save(new MutableDocument(r.TrackingNumber.ToUpperInvariant())
            .SetString("trackingNumber", r.TrackingNumber)
            .SetDate("receivedAtUtc", r.ReceivedAtUtc)
            .SetString("condition", r.Condition.ToString())
            .SetString("notes", r.Notes)
            .SetOptional("photoFile", r.PhotoFile)
            .SetInt("photoBytes", (int)Math.Min(int.MaxValue, r.PhotoBytes))
            .SetOptional("latitude", r.Latitude)
            .SetOptional("longitude", r.Longitude)
            .SetOptional("accuracyMeters", r.AccuracyMeters)
            .SetOptional("locationAtUtc", r.LocationAtUtc)
            .SetOptional("fixSeconds", r.FixSeconds)
            .Done());

    public IntakeRecord? Get(string trackingNumber) =>
        Collection.GetDocument(trackingNumber.ToUpperInvariant()) is { } doc ? Read(doc) : null;

    public IReadOnlyList<IntakeRecord> All()
    {
        using var query = database.CreateQuery($"SELECT META().id AS id FROM {CouchbaseDatabase.IntakesName}");
        return query.Execute().AllResults()
            .Select(r => Collection.GetDocument(r.GetString("id")!))
            .OfType<Document>()
            .Select(Read)
            .ToList();
    }

    public int Count()
    {
        using var query = database.CreateQuery($"SELECT COUNT(*) AS n FROM {CouchbaseDatabase.IntakesName}");
        return query.Execute().AllResults().FirstOrDefault()?.GetInt("n") ?? 0;
    }

    private static IntakeRecord Read(Document doc) => new()
    {
        TrackingNumber = doc.GetString("trackingNumber") ?? doc.Id,
        ReceivedAtUtc = doc.GetDate("receivedAtUtc"),
        Condition = Enum.TryParse<ParcelCondition>(doc.GetString("condition"), out var condition) ? condition : ParcelCondition.Good,
        Notes = doc.GetString("notes") ?? string.Empty,
        PhotoFile = doc.OptionalString("photoFile"),
        PhotoBytes = doc.GetInt("photoBytes"),
        Latitude = doc.OptionalDouble("latitude"),
        Longitude = doc.OptionalDouble("longitude"),
        AccuracyMeters = doc.OptionalDouble("accuracyMeters"),
        LocationAtUtc = doc.OptionalDate("locationAtUtc"),
        FixSeconds = doc.OptionalDouble("fixSeconds"),
    };
}
