using Couchbase.Lite;
using Couchbase.Lite.Query;

namespace ApexPost.Branch.Data;

/// <summary>
/// The one Couchbase Lite database of the app (registered as a singleton, opened once and closed when the app shuts down).
/// Repositories get their collection from here; ViewModels never see Couchbase types.
/// Community Edition does not encrypt the file, so no token, password or key is stored in it (see WEEK10-DESIGN.md).
/// </summary>
public sealed class CouchbaseDatabase : IDisposable
{
    public const string DatabaseName = "apexpost-branch";
    public const string ShipmentsName = "shipments";
    public const string IntakesName = "intakes";
    public const string OutboxName = "outbox";
    public const string NotificationsName = "notifications";
    public const string MetaName = "meta";

    private readonly Database _database;

    public CouchbaseDatabase()
        : this(Path.Combine(FileSystem.AppDataDirectory, "couchbase"))
    {
    }

    public CouchbaseDatabase(string directory)
    {
        Directory.CreateDirectory(directory);
        _database = new Database(DatabaseName, new DatabaseConfiguration { Directory = directory });

        Shipments = _database.CreateCollection(ShipmentsName);
        Intakes = _database.CreateCollection(IntakesName);
        Outbox = _database.CreateCollection(OutboxName);
        Notifications = _database.CreateCollection(NotificationsName);
        Meta = _database.CreateCollection(MetaName);

        // Indexes on what the screens search and filter by.
        Shipments.CreateIndex("idx_shipments_tracking", IndexBuilder.ValueIndex(ValueIndexItem.Property("trackingNumber")));
        Shipments.CreateIndex("idx_shipments_status", IndexBuilder.ValueIndex(ValueIndexItem.Property("status")));
        Intakes.CreateIndex("idx_intakes_tracking", IndexBuilder.ValueIndex(ValueIndexItem.Property("trackingNumber")));
        Outbox.CreateIndex("idx_outbox_state_created", IndexBuilder.ValueIndex(ValueIndexItem.Property("state"), ValueIndexItem.Property("createdAtUtc")));
        Notifications.CreateIndex("idx_notifications_received", IndexBuilder.ValueIndex(ValueIndexItem.Property("receivedAtUtc")));
    }

    public Collection Shipments { get; }

    public Collection Intakes { get; }

    public Collection Outbox { get; }

    public Collection Notifications { get; }

    public Collection Meta { get; }

    /// <summary>Runs several writes as one transaction, so an intake and its outbox entry are saved together or not at all.</summary>
    public void InTransaction(Action work) => _database.InBatch(work);

    public IQuery CreateQuery(string sqlPlusPlus) => _database.CreateQuery(sqlPlusPlus);

    public void Dispose() => _database.Dispose();
}
