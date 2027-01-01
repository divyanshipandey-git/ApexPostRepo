namespace ApexPost.Branch.Services.Device;

public enum PermissionOutcome
{
    Granted,
    Denied,
    DeniedPermanently,
    NotAvailable,
}

/// <summary>
/// Asks for a runtime permission at the moment a feature needs it (never at start-up) and explains a refusal.
/// "Denied" means the user said no this time and may be asked again; "denied permanently" means Android will no longer
/// show the question, so the only way forward is the system settings, which the message offers to open.
/// </summary>
public static class PermissionService
{
    public static bool IsAndroid => DeviceInfo.Platform == DevicePlatform.Android;

    public static Task<PermissionOutcome> EnsureCameraAsync() => EnsureAsync<Permissions.Camera>(
        "camera",
        "The camera is needed to scan a label or photograph a parcel.");

    public static Task<PermissionOutcome> EnsureLocationAsync() => EnsureAsync<Permissions.LocationWhenInUse>(
        "location",
        "Your location is needed to record where a parcel was received and to find the nearest branch.");

    /// <summary>Android 13 and later ask before notifications may be shown; older Android and Windows need no question.</summary>
    public static Task<PermissionOutcome> EnsureNotificationsAsync() => EnsureAsync<Permissions.PostNotifications>(
        "notifications",
        "Notifications are needed to show shipment updates and branch announcements.");

    private static async Task<PermissionOutcome> EnsureAsync<TPermission>(string name, string reason)
        where TPermission : Permissions.BasePermission, new()
    {
        try
        {
            var status = await Permissions.CheckStatusAsync<TPermission>();
            if (status == PermissionStatus.Granted)
            {
                return PermissionOutcome.Granted;
            }

            // Windows has no runtime prompt for these two; the feature itself decides whether it can work.
            if (!IsAndroid)
            {
                return PermissionOutcome.Granted;
            }

            var askedBefore = Preferences.Default.Get($"asked.{name}", false);
            var shouldExplain = Permissions.ShouldShowRationale<TPermission>();
            if (status == PermissionStatus.Denied && askedBefore && !shouldExplain)
            {
                return await ExplainAsync(name, reason, PermissionOutcome.DeniedPermanently);
            }

            Preferences.Default.Set($"asked.{name}", true);
            status = await Permissions.RequestAsync<TPermission>();
            if (status == PermissionStatus.Granted)
            {
                return PermissionOutcome.Granted;
            }

            var permanent = !Permissions.ShouldShowRationale<TPermission>();
            return await ExplainAsync(name, reason, permanent ? PermissionOutcome.DeniedPermanently : PermissionOutcome.Denied);
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or PermissionException or NotImplementedException or PlatformNotSupportedException)
        {
            return PermissionOutcome.NotAvailable;
        }
    }

    private static async Task<PermissionOutcome> ExplainAsync(string name, string reason, PermissionOutcome outcome)
    {
        if (outcome == PermissionOutcome.DeniedPermanently)
        {
            var open = await Navigator.ConfirmAsync(
                $"Permission needed: {name}",
                $"{reason} Access was refused and Android will not ask again. Open the app settings to allow it.",
                "Open settings",
                "Not now");
            if (open)
            {
                AppInfo.Current.ShowSettingsUI();
            }
        }
        else
        {
            await Navigator.AlertAsync(
                $"Permission needed: {name}",
                $"{reason} Without it this feature cannot run. You will be asked again the next time you use it.");
        }

        return outcome;
    }
}
