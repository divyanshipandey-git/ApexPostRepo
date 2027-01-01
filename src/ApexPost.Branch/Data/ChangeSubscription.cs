using Couchbase.Lite;

namespace ApexPost.Branch.Data;

/// <summary>
/// A change listener on a collection. Couchbase calls it on its own thread whenever a document in the collection changes.
/// A page subscribes when it appears and disposes the subscription when it disappears, so no listener outlives its page.
/// </summary>
public sealed class ChangeSubscription : IDisposable
{
    private readonly ListenerToken _token;
    private bool _disposed;

    public ChangeSubscription(Collection collection, Action onChanged)
    {
        _token = collection.AddChangeListener((_, _) => onChanged());
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _token.Remove();
    }
}
