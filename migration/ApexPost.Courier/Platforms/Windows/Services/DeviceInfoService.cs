namespace ApexPost.Courier.Services;

public sealed partial class DeviceInfoService
{
    // A PC's manufacturer and model are often generic ("System manufacturer"), so Windows shows the computer name instead,
    // e.g. "COUNTER-PC-01 · Windows 10.0.26100.0".
    private static partial string Describe(IDeviceInfo info) => $"{info.Name} \u00b7 Windows {info.VersionString}";
}
