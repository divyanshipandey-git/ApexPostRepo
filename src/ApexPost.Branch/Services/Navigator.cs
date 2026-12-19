using ApexPost.Branch.Models;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch.Services;

/// <summary>
/// The few navigation moves ViewModels ask for. Keeping them here means a ViewModel says "open the details" and does
/// not build pages itself. Absolute routes ("//shipments") match the FlyoutItem routes in AppShell.xaml; stack pages
/// (details, edit) are pushed with Navigation.PushAsync and receive their ViewModel through the page constructor.
/// </summary>
public static class Navigator
{
    private static AppServices? _services;
    private static Action? _showShell;
    private static Action<string?>? _showSignIn;

    public static void Initialize(AppServices services, Action showShell, Action<string?> showSignIn)
    {
        _services = services;
        _showShell = showShell;
        _showSignIn = showSignIn;
    }

    /// <summary>After a successful sign-in: the window root becomes AppShell.</summary>
    public static void ShowShell() => _showShell?.Invoke();

    /// <summary>After sign-out or a 401: the window root becomes the sign-in page, optionally with a message.</summary>
    public static void ShowSignIn(string? message = null) => _showSignIn?.Invoke(message);

    public static Task GoToAsync(string route) => Shell.Current.GoToAsync(route);

    public static Task OpenDetailsAsync(Shipment shipment)
    {
        var services = _services ?? throw new InvalidOperationException("Navigator is not initialised.");
        return Shell.Current.Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(services.Data, shipment, services.Changes)));
    }

    public static Task OpenEditAsync(Shipment shipment)
    {
        var services = _services ?? throw new InvalidOperationException("Navigator is not initialised.");
        return Shell.Current.Navigation.PushAsync(new ShipmentEditPage(ShipmentEditViewModel.ForEdit(services.Data, shipment, services.Changes)));
    }

    public static Task PopAsync() => Shell.Current.Navigation.PopAsync();

    public static Task PopToRootAsync() => Shell.Current.Navigation.PopToRootAsync();

    public static Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        Shell.Current.DisplayAlertAsync(title, message, accept, cancel);
}
