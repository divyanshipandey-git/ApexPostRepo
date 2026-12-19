namespace ApexPost.Branch.Services;

/// <summary>
/// The ONE place that knows the API base address. The value differs per platform, so the choice is made by a
/// platform-specific implementation under Platforms/ (multi-targeting): Windows talks to https://localhost, the Android
/// emulator reaches the PC through 10.0.2.2 and, because it does not trust the development certificate, uses the API's
/// plain-HTTP development address. See README.md for how to start the API for each platform.
/// </summary>
public static partial class ApiAddress
{
    /// <summary>The base address with a trailing slash, for the platform this build runs on.</summary>
    public static Uri BaseUri { get; } = new(PlatformBaseAddress());

    /// <summary>Text for the Settings page.</summary>
    public static string Display => BaseUri.ToString();

    private static partial string PlatformBaseAddress();
}
