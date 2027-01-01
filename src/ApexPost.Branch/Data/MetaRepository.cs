using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>Small facts about the cache itself, for example when the shipment list was last refreshed from the server.</summary>
public sealed class MetaRepository(CouchbaseDatabase database)
{
    public const string ShipmentsRefreshed = "shipments-refreshed";

    private Collection Collection => database.Meta;

    public DateTimeOffset? GetDate(string key) => Collection.GetDocument(key)?.OptionalDate("value");

    public void SetDate(string key, DateTimeOffset value) => Collection.Save(new MutableDocument(key).SetDate("value", value).Done());
}
