namespace ApexPost.Branch.Services;

public static partial class ApiAddress
{
    // Android emulator: 10.0.2.2 is the emulator's alias for the PC's localhost. The emulator does not trust the
    // development certificate, so Development uses the API's plain-HTTP address; cleartext is allowed for this one
    // address only (Platforms/Android/Resources/xml/network_security_config.xml).
    private static partial string PlatformBaseAddress() => "http://10.0.2.2:54403/";
}
