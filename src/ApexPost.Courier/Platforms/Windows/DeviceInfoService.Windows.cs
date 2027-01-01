namespace ApexPost.Courier.Services;

public sealed partial class DeviceInfoService
{
    private static partial string PlatformDetail() => $"Windows {DeviceInfo.Current.VersionString}";
}
