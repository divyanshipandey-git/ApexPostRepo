using System.Windows.Input;
using ApexPost.Branch.Helpers;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The floating bottom bar. <see cref="ActiveRoute"/> ("dashboard", "shipments" or "settings") highlights the current tab.
/// A tap goes to //route with Shell, except on the tab that is already active (no pointless navigation).
/// </summary>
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
        InitializeComponent();
        NavigateCommand = new AsyncRelayCommand(NavigateAsync);
        UpdateHighlight();
    }

    public string ActiveRoute
    {
        get => (string)GetValue(ActiveRouteProperty);
        set => SetValue(ActiveRouteProperty, value);
    }

    public ICommand NavigateCommand { get; }

    private Task NavigateAsync(object? parameter)
    {
        if (parameter is not string route || string.Equals(route, ActiveRoute, StringComparison.OrdinalIgnoreCase))
        {
            return Task.CompletedTask;
        }

        return Shell.Current.GoToAsync($"//{route}");
    }

    // Purely visual: tint the active tab.
    private void UpdateHighlight()
    {
        DashboardTab.BackgroundColor = Tint("dashboard");
        ShipmentsTab.BackgroundColor = Tint("shipments");
        SettingsTab.BackgroundColor = Tint("settings");
    }

    private Color Tint(string route) =>
        string.Equals(route, ActiveRoute, StringComparison.OrdinalIgnoreCase) ? ActiveTint : Colors.Transparent;
}
