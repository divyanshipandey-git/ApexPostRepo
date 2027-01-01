using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Data;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.Controls;

public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(
        nameof(ActiveRoute),
        typeof(string),
        typeof(FloatingBottomBar),
        string.Empty,
        propertyChanged: (bindable, _, _) => ((FloatingBottomBar)bindable).UpdateHighlight());

    public static readonly BindableProperty UnreadCountProperty = BindableProperty.Create(
        nameof(UnreadCount),
        typeof(int),
        typeof(FloatingBottomBar),
        0,
        propertyChanged: (bindable, _, _) => ((FloatingBottomBar)bindable).OnUnreadChanged());

    private static readonly Color ActiveTint = Color.FromArgb("#40FFFFFF");

    public FloatingBottomBar()
    {
        // The commands must exist before InitializeComponent: the XAML bindings read them while it runs,
        // and a plain property does not tell a binding when it changes later.
        NavigateCommand = new AsyncRelayCommand<string?>(NavigateAsync);
        ScanCommand = new AsyncRelayCommand(ScanAsync);
        InitializeComponent();
        UpdateHighlight();
    }

    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    /// <summary>Unread notifications, shown as a badge on the Alerts tab. Kept current by the notifications collection's change listener.</summary>
    public int UnreadCount
    {
        get => (int)GetValue(UnreadCountProperty);
        set => SetValue(UnreadCountProperty, value);
    }

    public bool HasUnread => UnreadCount > 0;

    public string UnreadText => UnreadCount > 99 ? "99+" : UnreadCount.ToString();

    public ICommand NavigateCommand { get; }

    public ICommand ScanCommand { get; }

    private Task NavigateAsync(string? route)
    {
        if (route is null || string.Equals(route, ActiveRoute, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync(Routes.Absolute(route));
    }

    // The global Scan action: the same scanner page every time, opened for "find a shipment".
    private static Task ScanAsync() => Shell.Current.GoToAsync($"{Routes.Scanner}?{QueryKeys.Purpose}={ScanPurpose.Find}");

    private ChangeSubscription? _subscription;
    private NotificationService? _notifications;

    // The bar is created by XAML, not by the container, so it looks the notification service up once when it gets its handler.
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        _subscription?.Dispose();
        _subscription = null;
        if (Handler?.MauiContext?.Services.GetService<NotificationService>() is { } notifications)
        {
            _notifications = notifications;
            _subscription = notifications.Subscribe(() => MainThread.BeginInvokeOnMainThread(RefreshUnread));
            RefreshUnread();
        }
    }

    private void RefreshUnread() => UnreadCount = _notifications?.UnreadCount() ?? 0;

    private void OnUnreadChanged()
    {
        OnPropertyChanged(nameof(HasUnread));
        OnPropertyChanged(nameof(UnreadText));
    }

    // Purely visual: tint the active tab.
    private void UpdateHighlight()
    {
        DashboardTab.BackgroundColor = Tint(Routes.Dashboard);
        ShipmentsTab.BackgroundColor = Tint(Routes.Shipments);
        NotificationsTab.BackgroundColor = Tint(Routes.Notifications);
        SettingsTab.BackgroundColor = Tint(Routes.Settings);
    }

    private Color Tint(string route) =>
        string.Equals(route, ActiveRoute, StringComparison.OrdinalIgnoreCase) ? ActiveTint : Colors.Transparent;
}
