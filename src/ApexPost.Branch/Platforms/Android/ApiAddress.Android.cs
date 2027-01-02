namespace ApexPost.Branch.Services;

public static partial class ApiAddress
{
    // Android emulator: 10.0.2.2 is the emulator's alias for the PC's localhost. A physical phone has no such alias: it reaches
    // the PC's API through `adb reverse tcp:54403 tcp:54403` (USB), which makes the phone's own localhost:54403 the PC's API.
    // Neither trusts the development certificate, so Development uses the API's plain-HTTP address; cleartext is allowed for
    // these two hosts only (Platforms/Android/Resources/xml/network_security_config.xml).
    private static partial string PlatformBaseAddress() =>
        DeviceInfo.Current.DeviceType == DeviceType.Physical ? "http://localhost:54403/" : "http://10.0.2.2:54403/";
}
