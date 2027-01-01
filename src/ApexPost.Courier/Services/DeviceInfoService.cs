namespace ApexPost.Courier.Services;

/// <summary>
/// Wraps <see cref="DeviceInfo"/>. The line that differs per platform is a partial method: the Android and Windows
/// parts live under Platforms/.
/// </summary>
public sealed partial class DeviceInfoService : IDeviceInfoService
{
    public string Describe() => $"{DeviceInfo.Current.Manufacturer} {DeviceInfo.Current.Model}, {PlatformDetail()}";

    private static partial string PlatformDetail();
}
