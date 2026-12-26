using System.Windows.Input;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;

namespace ApexPost.Branch.Controls;

public partial class FloatingBottomBar : ContentView
{
    public static readonly BindableProperty ActiveRouteProperty = BindableProperty.Create(
        nameof(ActiveRoute),
        typeof(string),
        typeof(FloatingBottomBar),
        string.Empty,
        propertyChanged: (bindable, _, _) => ((FloatingBottomBar)bindable).UpdateHighlight());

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

    // Purely visual: tint the active tab.
    private void UpdateHighlight()
    {
        DashboardTab.BackgroundColor = Tint(Routes.Dashboard);
        ShipmentsTab.BackgroundColor = Tint(Routes.Shipments);
        SettingsTab.BackgroundColor = Tint(Routes.Settings);
    }

    private Color Tint(string route) =>
        string.Equals(route, ActiveRoute, StringComparison.OrdinalIgnoreCase) ? ActiveTint : Colors.Transparent;
}
