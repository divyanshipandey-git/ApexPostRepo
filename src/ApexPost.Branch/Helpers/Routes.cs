namespace ApexPost.Branch.Helpers;

/// <summary>
/// The Shell route names and the app name in one place. XAML uses them with <c>{x:Static helpers:Routes.Dashboard}</c>
/// and C# with <c>Routes.Dashboard</c>, so a route string that must match the FlyoutItem can never drift apart.
/// </summary>
public static class Routes
{
    public const string Dashboard = "dashboard";
    public const string Shipments = "shipments";
    public const string NewShipment = "newshipment";
    public const string Settings = "settings";

    public const string AppName = "ApexPost Branch";

    /// <summary>The absolute Shell route ("//shipments") for a route name.</summary>
    public static string Absolute(string route) => $"//{route}";
}
