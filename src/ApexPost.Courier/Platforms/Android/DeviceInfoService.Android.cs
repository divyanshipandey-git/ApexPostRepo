namespace ApexPost.Courier.Services;

public sealed partial class DeviceInfoService
{
    private static partial string PlatformDetail() => $"Android {DeviceInfo.Current.VersionString} (API {(int)Android.OS.Build.VERSION.SdkInt})";
}
