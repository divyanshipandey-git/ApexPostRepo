using ApexPost.Branch.Views;

namespace ApexPost.Branch.Helpers;

/// <summary>
/// Registers the pushed pages with Shell. The five flyout routes are declared in AppShell.xaml; these eleven are
/// reached with GoToAsync("route?name=value"), GoToAsync("route", parameters) or the relative routes ".." and "../route".
/// </summary>
public static class RouteRegistry
{
    public static void Register()
    {
        Routing.RegisterRoute(Routes.ShipmentDetails, typeof(ShipmentDetailsPage));
        Routing.RegisterRoute(Routes.ShipmentEdit, typeof(ShipmentEditPage));
        Routing.RegisterRoute(Routes.Scanner, typeof(ScannerPage));
        Routing.RegisterRoute(Routes.Intake, typeof(IntakePage));
        Routing.RegisterRoute(Routes.Label, typeof(LabelPage));
        Routing.RegisterRoute(Routes.BranchFinder, typeof(BranchFinderPage));
        Routing.RegisterRoute(Routes.DayReport, typeof(DayReportPage));
        Routing.RegisterRoute(Routes.CsvImport, typeof(CsvImportPage));
        Routing.RegisterRoute(Routes.DispatchBag, typeof(DispatchBagPage));
        Routing.RegisterRoute(Routes.BagSummary, typeof(BagSummaryPage));
        Routing.RegisterRoute(Routes.Outbox, typeof(OutboxPage));
    }
}
