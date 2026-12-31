namespace ApexPost.Courier.Services;

public sealed partial class DeviceInfoService
{
    // Same text as the legacy Android code (Build.Manufacturer, Build.Model, Build.VERSION.Release), e.g. "samsung SM-A155F · Android 15".
    private static partial string Describe(IDeviceInfo info) => $"{info.Manufacturer} {info.Model} \u00b7 Android {info.VersionString}";
}
