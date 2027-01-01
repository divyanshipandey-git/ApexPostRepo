using ApexPost.Branch.Controls;
using ApexPost.Branch.Data;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Push;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

public partial class App : Application
{
    private readonly SessionState _session;
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private readonly IServiceProvider _services;
    private readonly OutboxService _outbox;
    private readonly NotificationService _notifications;
    private readonly NotificationOpener _opener;
    private readonly CouchbaseDatabase _database;
    private Window? _window;
    private BannerOverlay? _banner;

    public App(
        SessionState session,
        IShipmentDataService data,
        ShipmentChangeNotifier changes,
        IServiceProvider services,
        OutboxService outbox,
        NotificationService notifications,
        NotificationOpener opener,
        CouchbaseDatabase database,
        PushService push)
    {
        InitializeComponent();
        ThemeManager.Initialize();

        _session = session;
        _data = data;
        _changes = changes;
        _services = services;
        _outbox = outbox;
        _notifications = notifications;
        _opener = opener;
        _database = database;

        // Firebase messages (Android): start listening, and read the token again if alerts were on.
        push.Attach();
        _ = push.RefreshAsync();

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

        // The banner shows every new notification (from Firebase or from the app itself) at the top of the screen.
        _banner = new BannerOverlay(_window, _opener);
        _window.AddOverlay(_banner);
        _notifications.BannerRequested += _banner.Show;

        // Couchbase is closed when the window goes away.
        _window.Destroying += (_, _) => _database.Dispose();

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

    // Sending the waiting changes also starts when the app comes back to the front.
    protected override void OnResume() => _outbox.OnAppResumed();

    private void ShowShell()
    {
        // A new Shell for every sign-in; drop the old subscribers so nothing from the previous session stays alive.
        _changes.Reset();
        SetRoot(_services.GetRequiredService<AppShell>());
        ThemeManager.SetSignInPage(false);

        // A notification tapped while the app was closed is opened now that the Shell exists.
        _ = MainThread.InvokeOnMainThreadAsync(_opener.ContinueWaitingAsync);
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
