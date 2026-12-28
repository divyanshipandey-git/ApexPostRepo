using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The small seam between ViewModels and navigation, so a ViewModel never touches a page.
/// Everything goes through Shell routes: absolute routes ("//shipments") for the flyout, relative ones ("..", "../route")
/// for the pushed pages, and query parameters or <see cref="ShellNavigationQueryParameters"/> for the data.
/// </summary>
public static class Navigator
{
    private static Action? _showShell;
    private static Action<string?>? _showSignIn;

    public static void Initialize(Action showShell, Action<string?> showSignIn)
    {
        _showShell = showShell;
        _showSignIn = showSignIn;
    }

    public static void ShowShell() => _showShell?.Invoke();

    public static void ShowSignIn(string? message = null) => _showSignIn?.Invoke(message);

    public static Task GoToAsync(string route) => Shell.Current.GoToAsync(route);

    public static Task GoToAsync(string route, ShellNavigationQueryParameters parameters) => Shell.Current.GoToAsync(route, parameters);

    public static Task OpenDetailsAsync(Shipment shipment) =>
        GoToAsync($"{Helpers.Routes.ShipmentDetails}?{Helpers.QueryKeys.TrackingNumber}={Uri.EscapeDataString(shipment.TrackingNumber)}");

    public static Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        Shell.Current.DisplayAlertAsync(title, message, accept, cancel);

    public static Task AlertAsync(string title, string message, string cancel = "OK") =>
        Shell.Current.DisplayAlertAsync(title, message, cancel);
}
