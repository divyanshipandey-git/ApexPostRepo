using ApexPost.Branch.Services.Sync;
using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>The outbox collection: every change that still has to reach the server. Entries survive an app restart.</summary>
public sealed class OutboxRepository(CouchbaseDatabase database) : IOutboxStore
{
    private Collection Collection => database.Outbox;

    public void Save(OutboxEntry entry)
    {
        var doc = new MutableDocument(entry.Id)
            .SetString("operation", entry.Operation.ToString())
            .SetString("trackingNumber", entry.TrackingNumber)
            .SetString("payloadJson", entry.PayloadJson)
            .SetOptional("baseVersion", entry.BaseVersion)
            .SetDate("createdAtUtc", entry.CreatedAtUtc)
            .SetInt("attempts", entry.Attempts)
            .SetOptional("lastError", entry.LastError)
            .SetOptional("nextAttemptAtUtc", entry.NextAttemptAtUtc)
            .SetString("state", entry.State.ToString())
            .SetOptional("serverStatus", entry.ServerStatus)
            .SetOptional("serverVersion", entry.ServerVersion)
            .SetOptional("requestedStatus", entry.RequestedStatus)
            .Done();
        Collection.Save(doc);
    }

    public void Remove(string id)
    {
        var doc = Collection.GetDocument(id);
        if (doc is not null)
        {
            Collection.Delete(doc);
        }
    }

    public OutboxEntry? Get(string id) => Collection.GetDocument(id) is { } doc ? Read(doc) : null;

    public IReadOnlyList<OutboxEntry> All() => Ids().Select(id => Collection.GetDocument(id)).OfType<Document>().Select(Read)
        .OrderBy(e => e.CreatedAtUtc).ToList();

    public IReadOnlyList<OutboxEntry> PendingOldestFirst() => All().Where(e => e.State == OutboxState.Pending).ToList();

    public int CountWaiting() => All().Count(e => e.State == OutboxState.Pending);

    public ChangeSubscription Subscribe(Action onChanged) => new(Collection, onChanged);

    private IEnumerable<string> Ids()
    {
        using var query = database.CreateQuery($"SELECT META().id AS id FROM {CouchbaseDatabase.OutboxName}");
        return query.Execute().AllResults().Select(r => r.GetString("id")!).ToList();
    }

    private static OutboxEntry Read(Document doc) => new()
    {
        Id = doc.Id,
        Operation = Enum.Parse<OutboxOperation>(doc.GetString("operation")!),
        TrackingNumber = doc.GetString("trackingNumber") ?? string.Empty,
        PayloadJson = doc.GetString("payloadJson") ?? "{}",
        BaseVersion = doc.OptionalString("baseVersion"),
        CreatedAtUtc = doc.GetDate("createdAtUtc"),
        Attempts = doc.GetInt("attempts"),
        LastError = doc.OptionalString("lastError"),
        NextAttemptAtUtc = doc.OptionalDate("nextAttemptAtUtc"),
        State = Enum.Parse<OutboxState>(doc.GetString("state")!),
        ServerStatus = doc.OptionalString("serverStatus"),
        ServerVersion = doc.OptionalString("serverVersion"),
        RequestedStatus = doc.OptionalString("requestedStatus"),
    };
}
