namespace ApexPost.Branch.Services;

public enum PermissionOutcome
{
    Granted,

    /// <summary>Refused this time; the app may ask again later.</summary>
    Denied,

    /// <summary>Refused for good ("Don't ask again", or refused twice on Android 11+): only the system settings can change it.</summary>
    DeniedPermanently,

    /// <summary>The device or platform does not have the feature (for example no camera API on this Windows PC).</summary>
    NotSupported
}

/// <summary>
/// Camera and location permissions, asked at the moment a feature needs them (decision D4), never at start-up.
/// <list type="bullet">
/// <item>Permissions.RequestAsync shows the system dialog.</item>
/// <item>After a refusal, Android's ShouldShowRationale tells "refused once" (true) from "refused permanently" (false): once the
/// user has chosen "Don't ask again", RequestAsync returns Denied at once without a dialog.</item>
/// <item>Both cases get a clear message with an Open settings action (AppInfo.ShowSettingsUI).</item>
/// </list>
/// </summary>
public sealed class PermissionService
{
    private readonly IAppInfo _appInfo;

    public PermissionService(IAppInfo appInfo)
    {
        _appInfo = appInfo;
    }

    public Task<PermissionOutcome> RequestCameraAsync() => RequestAsync<Permissions.Camera>();

    public Task<PermissionOutcome> RequestLocationAsync() => RequestAsync<Permissions.LocationWhenInUse>();

    /// <summary>The message a page shows for a refused permission.</summary>
    public static string MessageFor(PermissionOutcome outcome, string feature, string alternative) => outcome switch
    {
        PermissionOutcome.Denied =>
            $"ApexPost Branch needs {feature}. You refused it this time. {alternative} You can allow it in Settings.",
        PermissionOutcome.DeniedPermanently =>
            $"{Capitalise(feature)} is turned off for ApexPost Branch. Android will not ask again, so only Settings can turn it on. {alternative}",
        PermissionOutcome.NotSupported =>
            $"{Capitalise(feature)} is not available on this device. {alternative}",
        _ => ""
    };

    /// <summary>Opens the app's page in the system settings, where the user can allow the permission.</summary>
    public void OpenSettings() => _appInfo.ShowSettingsUI();

    public static async Task<PermissionOutcome> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        try
        {
            var status = await MainThread.InvokeOnMainThreadAsync(Permissions.CheckStatusAsync<TPermission>);
            if (status is PermissionStatus.Granted or PermissionStatus.Limited)
                return PermissionOutcome.Granted;

            status = await MainThread.InvokeOnMainThreadAsync(Permissions.RequestAsync<TPermission>);
            if (status is PermissionStatus.Granted or PermissionStatus.Limited)
                return PermissionOutcome.Granted;

            if (DeviceInfo.Current.Platform == DevicePlatform.Android && !Permissions.ShouldShowRationale<TPermission>())
                return PermissionOutcome.DeniedPermanently;

            return PermissionOutcome.Denied;
        }
        catch (FeatureNotSupportedException)
        {
            return PermissionOutcome.NotSupported;
        }
        catch (PermissionException exception)
        {
            // The permission is missing from the manifest: a build mistake, logged so it shows up during testing.
            ErrorLog.Write("Permission", exception);
            return PermissionOutcome.NotSupported;
        }
    }

    private static string Capitalise(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];
}
