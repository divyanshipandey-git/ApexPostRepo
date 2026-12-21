using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The composition root. The session and the data service are created once, here, and handed to ViewModels through
/// constructors. Changing the one line marked SWITCH changes the whole app between sample data and the live API.
/// </summary>
public partial class App : Application
{
    private readonly AppServices _services;
    private Window? _window;

    public App()
    {
        InitializeComponent();
        ThemeManager.Apply(ThemeManager.IsDark);

        var session = new SessionState();

        // SWITCH: use InMemoryShipmentDataService for sample data (Week 7) or ApiShipmentDataService for the live API (Week 8).
        IShipmentDataService data = new ApiShipmentDataService(ApiClientFactory.Create(ApiAddress.BaseUri, session), session);
        // IShipmentDataService data = new InMemoryShipmentDataService(session);

        _services = new AppServices(session, data);
        Navigator.Initialize(_services, ShowShell, ShowSignIn);
        session.SessionExpired += message => MainThread.BeginInvokeOnMainThread(() => ShowSignIn(message));
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        _window = new Window(new LoginPage(new LoginViewModel(_services.Data)))
        {
            Title = " ", // the navy app bar already shows the name; a blank caption avoids a second, tiny one
        };
        ThemeManager.SetSignInPage(true); // the app starts on the sign-in page
        return _window;
    }

    private void ShowShell()
    {
        // A new change notifier for every sign-in, so nothing from the previous session stays subscribed.
        _services.Changes = new ShipmentChangeNotifier();
        SetRoot(new AppShell(_services));
        ThemeManager.SetSignInPage(false);
    }

    private void ShowSignIn(string? message)
    {
        SetRoot(new LoginPage(new LoginViewModel(_services.Data, message)));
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
