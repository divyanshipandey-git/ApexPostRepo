namespace ApexPost.Branch.Services;

/// <summary>
/// The objects created once in <see cref="App"/> and handed to ViewModels through their constructors
/// (no dependency-injection container).
/// </summary>
public sealed class AppServices
{
    public AppServices(SessionState session, IShipmentDataService data)
    {
        Session = session;
        Data = data;
    }

    public SessionState Session { get; }

    public IShipmentDataService Data { get; }

    /// <summary>Announces "a shipment was created, changed or deleted" so the list and the dashboard reload. New for every sign-in.</summary>
    public ShipmentChangeNotifier Changes { get; set; } = new();
}

/// <summary>A tiny event: the edit and details screens raise it after a successful save or delete.</summary>
public sealed class ShipmentChangeNotifier
{
    public event Func<Task>? Changed;

    public async Task RaiseChangedAsync()
    {
        if (Changed is null)
        {
            return;
        }

        foreach (var handler in Changed.GetInvocationList().Cast<Func<Task>>())
        {
            await handler();
        }
    }
}
