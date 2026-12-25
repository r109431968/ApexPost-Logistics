namespace ApexPost.Branch.Services;

/// <summary>
/// Vibration after a scan on Android: a short buzz for success, a long one for a rejected scan (Part F). The colour flash is
/// done by the scanner page itself. On Windows there is no vibration, and nothing happens.
/// </summary>
public sealed class ScanFeedback
{
    private readonly IVibration _vibration;

    public ScanFeedback(IVibration vibration)
    {
        _vibration = vibration;
    }

    public void Success() => Vibrate(TimeSpan.FromMilliseconds(60));

    public void Rejected() => Vibrate(TimeSpan.FromMilliseconds(350));

    private void Vibrate(TimeSpan duration)
    {
        if (DeviceInfo.Current.Platform != DevicePlatform.Android || !_vibration.IsSupported)
            return;
        try
        {
            _vibration.Vibrate(duration);
        }
        catch (Exception exception) when (exception is FeatureNotSupportedException or PermissionException)
        {
            ErrorLog.Write("Vibration", exception);
        }
    }
}
