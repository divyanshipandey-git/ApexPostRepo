namespace ApexPost.Branch.Services;

/// <summary>Watches the network. Raises <see cref="Changed"/> only when the state really changes (online to offline or back).</summary>
public sealed class ConnectivityMonitor : IDisposable
{
    public ConnectivityMonitor()
    {
        IsOnline = Connectivity.Current.NetworkAccess == NetworkAccess.Internet;
        Connectivity.Current.ConnectivityChanged += OnConnectivityChanged;
    }

    public bool IsOnline { get; private set; }

    /// <summary>True means the connection just came back, false that it was lost.</summary>
    public event Action<bool>? Changed;

    private void OnConnectivityChanged(object? sender, ConnectivityChangedEventArgs e)
    {
        var online = e.NetworkAccess == NetworkAccess.Internet;
        if (online == IsOnline)
        {
            return;
        }

        IsOnline = online;
        Changed?.Invoke(online);
    }

    public void Dispose() => Connectivity.Current.ConnectivityChanged -= OnConnectivityChanged;
}
