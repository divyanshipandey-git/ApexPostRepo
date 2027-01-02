namespace ApexPost.Branch.Helpers;

/// <summary>
/// Every route and query-parameter name in one place. The first five are the flyout (absolute routes, "//name");
/// the rest are pushed pages registered with Routing.RegisterRoute (see <see cref="RouteRegistry"/>).
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";
    public const string Notifications = "notifications";

    public const string ShipmentDetails = "shipment-details";
    public const string ShipmentEdit = "shipment-edit";
    public const string Scanner = "scanner";
    public const string Intake = "intake";
    public const string DispatchBag = "dispatch-bag";
    public const string BagSummary = "bag-summary";
    public const string Label = "label";
    public const string CsvImport = "csv-import";
    public const string BranchFinder = "branch-finder";
    public const string DayReport = "day-report";
    public const string Outbox = "outbox";

    public const string AppName = "ApexPost Branch";

    public static string Absolute(string route) => $"//{route}";
}

/// <summary>Names of the query parameters and of the objects passed between pages.</summary>
public static class QueryKeys
{
    public const string TrackingNumber = "trackingNumber";
    public const string Purpose = "purpose";
    public const string Mode = "mode";
    public const string Scanned = "scanned";
    public const string Bag = "bag";
    public const string Status = "status";
}

/// <summary>Why the scanner page was opened: it is one page reused for three jobs (scanner?purpose=find, intake or bag).</summary>
public enum ScanPurpose
{
    Find,
    Intake,
    Bag,
}
