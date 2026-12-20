using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The Shell after sign-in. The page of each FlyoutItem is created here, in code, with its ViewModel handed to the
/// constructor (no dependency-injection container, no DataTemplate route registration).
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(AppServices services)
    {
        InitializeComponent();

        var list = new ShipmentListViewModel(services.Data, services.Changes);
        var dashboard = new DashboardViewModel(services.Data, services.Session, list, services.Changes);

        Helpers.ThemeManager.UpdateShellIconColor(Helpers.ThemeManager.IsDark, this);

        BindingContext = new ShellViewModel(services.Data, services.Session);

        DashboardContent.Content = new DashboardPage(dashboard);
        ShipmentsContent.Content = new ShipmentsPage(list);
        NewShipmentContent.Content = new ShipmentEditPage(ShipmentEditViewModel.ForCreate(services.Data, services.Changes));
        SettingsContent.Content = new SettingsPage(new SettingsViewModel(services.Data, services.Session));
    }
}
