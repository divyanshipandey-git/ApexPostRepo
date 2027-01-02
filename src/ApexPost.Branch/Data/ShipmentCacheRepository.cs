using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Sync;
using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>The shipments collection: the masked copy of every shipment the app has read (see <see cref="ShipmentCacheRules"/>).</summary>
public sealed class ShipmentCacheRepository(CouchbaseDatabase database)
{
    private Collection Collection => database.Shipments;

    /// <summary>Stores shipments read from the server. A shipment the server no longer lists stays until <see cref="Remove"/>.</summary>
    public void Upsert(IEnumerable<Shipment> shipments, string? version = null, DateTimeOffset? at = null)
    {
        var now = at ?? DateTimeOffset.UtcNow;
        database.InTransaction(() =>
        {
            foreach (var shipment in shipments)
            {
                var existing = Collection.GetDocument(shipment.TrackingNumber);
                Save(ShipmentCacheRules.ForStorage(shipment), version ?? existing?.OptionalString("version"), now);
            }
        });
    }

    public void SetVersion(string trackingNumber, string version)
    {
        if (Collection.GetDocument(trackingNumber)?.ToMutable() is { } doc)
        {
            Collection.Save(doc.SetString("version", version).Done());
        }
    }

    /// <summary>A status chosen on the device, shown at once. The version stays the one the change was made against.</summary>
    public void SetStatus(string trackingNumber, ShipmentStatus status, string? version = null)
    {
        if (Collection.GetDocument(trackingNumber)?.ToMutable() is { } doc)
        {
            doc.SetInt("status", (int)status);
            doc.SetDate("updatedAtUtc", DateTimeOffset.UtcNow);
            if (version is not null)
            {
                doc.SetString("version", version);
            }

            Collection.Save(doc);
        }
    }

    public void Remove(string trackingNumber)
    {
        if (Collection.GetDocument(trackingNumber) is { } doc)
        {
            Collection.Delete(doc);
        }
    }

    public CachedShipment? Get(string trackingNumber) => Collection.GetDocument(trackingNumber) is { } doc ? Read(doc) : null;

    /// <summary>All cached shipments, optionally of one status (the query uses the status index).</summary>
    public IReadOnlyList<CachedShipment> All(ShipmentStatus? status = null)
    {
        var sql = $"SELECT META().id AS id FROM {CouchbaseDatabase.ShipmentsName}" + (status is null ? string.Empty : " WHERE status = $status");
        using var query = database.CreateQuery(sql);
        if (status is { } s)
        {
            query.Parameters.SetInt("status", (int)s);
        }

        return query.Execute().AllResults()
            .Select(r => Collection.GetDocument(r.GetString("id")!))
            .OfType<Document>()
            .Select(Read)
            .ToList();
    }

    public ChangeSubscription Subscribe(Action onChanged) => new(Collection, onChanged);

    private void Save(Shipment s, string? version, DateTimeOffset cachedAt)
    {
        var doc = new MutableDocument(s.TrackingNumber)
            .SetString("trackingNumber", s.TrackingNumber)
            .SetInt("status", (int)s.Status)
            .SetDouble("weightKg", s.WeightKg)
            .SetString("recipientName", s.RecipientName)
            .SetString("recipientPhone", s.RecipientPhone)
            .SetString("recipientCity", s.RecipientCity)
            .SetString("recipientCountry", s.RecipientCountry)
            .SetOptional("specialInstructions", s.SpecialInstructions)
            .SetDouble("surchargeAmount", s.SurchargeAmount)
            .SetDate("createdAtUtc", s.CreatedAtUtc)
            .SetOptional("updatedAtUtc", s.UpdatedAtUtc)
            .SetOptional("lastScanAtUtc", s.LastScanAtUtc)
            .SetInt("scanCount", s.ScanCount)
            .SetOptional("latestScanLocation", s.LatestScanLocation)
            .SetOptional("version", version)
            .SetDate("cachedAtUtc", cachedAt)
            .Done();
        Collection.Save(doc);
    }

    private static CachedShipment Read(Document doc) => new(
        new Shipment
        {
            TrackingNumber = doc.GetString("trackingNumber") ?? doc.Id,
            Status = (ShipmentStatus)doc.GetInt("status"),
            WeightKg = doc.GetDouble("weightKg"),
            RecipientName = doc.GetString("recipientName") ?? string.Empty,
            RecipientPhone = doc.GetString("recipientPhone") ?? string.Empty,
            RecipientAddress = ShipmentCacheRules.AddressNotKept,
            RecipientCity = doc.GetString("recipientCity") ?? string.Empty,
            RecipientCountry = doc.GetString("recipientCountry") ?? "US",
            SpecialInstructions = doc.OptionalString("specialInstructions"),
            SurchargeAmount = doc.GetDouble("surchargeAmount"),
            CreatedAtUtc = doc.GetDate("createdAtUtc"),
            UpdatedAtUtc = doc.OptionalDate("updatedAtUtc"),
            LastScanAtUtc = doc.OptionalDate("lastScanAtUtc"),
            ScanCount = doc.GetInt("scanCount"),
            LatestScanLocation = doc.OptionalString("latestScanLocation"),
        },
        doc.OptionalString("version"),
        doc.GetDate("cachedAtUtc"));
}
