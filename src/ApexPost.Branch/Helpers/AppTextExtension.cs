namespace ApexPost.Branch.Helpers;

/// <summary>
/// Custom markup extension: <c>Text="{helpers:AppText SignInTitle}"</c> looks the wording up in <see cref="UiText"/>.
/// All screen wording lives in one table (easy to review, and ready for translation); a missing key shows as "[Key]"
/// so a typo is visible immediately instead of leaving a blank label. It also supplies format strings (second use):
/// <c>StringFormat={helpers:AppText WeightFormat}</c> gives "2.50 kg" on the list and on the details page from one definition.
/// </summary>
[ContentProperty(nameof(Key))]
[AcceptEmptyServiceProvider]
public sealed class AppTextExtension : IMarkupExtension<string>
{
    public string Key { get; set; } = string.Empty;

    public string ProvideValue(IServiceProvider serviceProvider) => UiText.Get(Key);

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}

/// <summary>The wording of the app.</summary>
public static class UiText
{
    private static readonly Dictionary<string, string> Texts = new()
    {
        ["AppName"] = "ApexPost Branch",
        ["Tagline"] = "Parcels, scans and deliveries for branch staff",
        ["SignInTitle"] = "Sign in",
        ["SignInButton"] = "Sign in",
        ["EmailLabel"] = "E-mail",
        ["EmailPlaceholder"] = "name@example.com",
        ["PasswordLabel"] = "Password",
        ["PasswordPlaceholder"] = "Your password",
        ["DashboardTitle"] = "Dashboard",
        ["ShipmentsTitle"] = "Shipments",
        ["NewShipmentTitle"] = "New shipment",
        ["SettingsTitle"] = "Settings",
        ["CreatedToday"] = "Created today",
        ["InTransit"] = "In transit",
        ["Delivered"] = "Delivered",
        ["Failed"] = "Failed",
        ["QuickActions"] = "Quick actions",
        ["SearchPlaceholder"] = "Search by city",
        ["NoShipments"] = "No shipments match.",
        ["Overview"] = "Overview",
        ["ScanHistory"] = "Scan history",
        ["NoScans"] = "No scans yet.",
        ["Save"] = "Save",
        ["Cancel"] = "Cancel",
        ["Edit"] = "Edit",
        ["Delete"] = "Delete",
        ["Retry"] = "Retry",
        ["SignOut"] = "Sign out",
        ["DarkTheme"] = "Dark theme",
        ["ApiAddress"] = "API address",
        ["DataSource"] = "Data",
        ["SignedInAs"] = "Signed in as",

        // Format strings: used as StringFormat={helpers:AppText WeightFormat}, so a number or date is formatted the same way on every screen.
        ["WeightFormat"] = "{0:F2} kg",
        ["MoneyFormat"] = "{0:F2}",
        ["LongDateFormat"] = "{0:dddd, d MMMM yyyy}",
    };

    public static string Get(string key) => Texts.TryGetValue(key, out var text) ? text : $"[{key}]";
}
