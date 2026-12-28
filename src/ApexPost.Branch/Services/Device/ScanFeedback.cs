namespace ApexPost.Branch.Services.Device;

/// <summary>Vibration for a scan result. Android only: on Windows there is nothing to vibrate, so the call does nothing.</summary>
public static class ScanFeedback
{
    public static void Accepted() => Vibrate(TimeSpan.FromMilliseconds(80));

    public static void Rejected() => Vibrate(TimeSpan.FromMilliseconds(350));

    private static void Vibrate(TimeSpan duration)
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            return;
        }

        try
        {
            Vibration.Default.Vibrate(duration);
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or PermissionException)
        {
            // A device without a vibrator simply gives no vibration; the colour flash still shows the result.
        }
    }
}
