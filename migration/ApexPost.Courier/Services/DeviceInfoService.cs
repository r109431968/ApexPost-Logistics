namespace ApexPost.Courier.Services;

/// <summary>
/// Replaces the Android-only DeviceInfoService (Android.OS.Build) that the Xamarin service locator found. It wraps MAUI's
/// <see cref="IDeviceInfo"/>; the platform halves format the description (Platforms/Android/Services, Platforms/Windows/Services).
/// </summary>
public sealed partial class DeviceInfoService(IDeviceInfo deviceInfo) : IDeviceInfoService
{
    public string GetDeviceDescription() => Describe(deviceInfo);

    private static partial string Describe(IDeviceInfo info);
}
