namespace ApexPost.Branch.Services;

/// <summary>
/// Tells the list and the dashboard that shipments changed (created, edited, deleted) so they reload from the API.
/// <see cref="Reset"/> drops every subscriber; it runs when a new Shell is built after sign-in, so nothing from the
/// previous session stays subscribed.
/// </summary>
public sealed class ShipmentChangeNotifier
{
    public event Func<Task>? Changed;

    public void Reset() => Changed = null;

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
