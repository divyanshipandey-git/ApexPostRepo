using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

public partial class App : Application
{
    private readonly SessionState _session;
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private readonly IServiceProvider _services;
    private Window? _window;

    public App(SessionState session, IShipmentDataService data, ShipmentChangeNotifier changes, IServiceProvider services)
    {
        InitializeComponent();
        ThemeManager.Initialize();

        _session = session;
        _data = data;
        _changes = changes;
        _services = services;

        Navigator.Initialize(ShowShell, ShowSignIn);
        session.SessionExpired += message => MainThread.BeginInvokeOnMainThread(() => ShowSignIn(message));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        _window = new Window(new LoginPage(new LoginViewModel(_data)))
        {
            Title = " ", // the navy app bar already shows the name; a blank caption avoids a second, tiny one
        };
        ThemeManager.SetSignInPage(true); // the app starts on the sign-in page
        _ = RestoreSessionAsync();
        return _window;
    }

    /// <summary>A still-valid token from SecureStorage signs the user in again without a connection.</summary>
    private async Task RestoreSessionAsync()
    {
        if (await _session.RestoreAsync())
        {
            ShowShell();
        }
    }

    private void ShowShell()
    {
        // A new Shell for every sign-in; drop the old subscribers so nothing from the previous session stays alive.
        _changes.Reset();
        SetRoot(_services.GetRequiredService<AppShell>());
        ThemeManager.SetSignInPage(false);
    }

    private void ShowSignIn(string? message)
    {
        SetRoot(new LoginPage(new LoginViewModel(_data, message)));
        ThemeManager.SetSignInPage(true);
    }

    private void SetRoot(Page page)
    {
        if (_window is not null)
        {
            _window.Page = page;
        }
    }
}
