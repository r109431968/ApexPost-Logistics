namespace ApexPost.Branch.Services;

/// <summary>
/// The user's settings, kept with Preferences so they survive a restart. The Settings page binds to them two-way through
/// SettingsViewModel. The defaults below are the starting values of decisions D2 (photo size), D3 (GPS) and D7 (bag limit);
/// the reasons are in DECISIONS.md.
/// </summary>
public sealed class AppSettings
{
    public const int DefaultBagLimit = 20;
    public const int DefaultPhotoMaxSize = 1600;
    public const int DefaultPhotoQuality = 80;
    public const int DefaultPhotoKeepDays = 30;
    public const int DefaultGpsTimeoutSeconds = 10;

    private readonly IPreferences _preferences;

    public AppSettings(IPreferences preferences)
    {
        _preferences = preferences;
    }

    /// <summary>D7: the most tracking numbers one dispatch bag may hold.</summary>
    public int BagLimit
    {
        get => _preferences.Get(Keys.BagLimit, DefaultBagLimit);
        set => _preferences.Set(Keys.BagLimit, Math.Clamp(value, 1, 200));
    }

    /// <summary>D2: the longest side of a saved intake photo in pixels; 0 keeps the full camera size.</summary>
    public int PhotoMaxSize
    {
        get => _preferences.Get(Keys.PhotoMaxSize, DefaultPhotoMaxSize);
        set => _preferences.Set(Keys.PhotoMaxSize, Math.Max(0, value));
    }

    /// <summary>D2: JPEG quality 1–100.</summary>
    public int PhotoQuality
    {
        get => _preferences.Get(Keys.PhotoQuality, DefaultPhotoQuality);
        set => _preferences.Set(Keys.PhotoQuality, Math.Clamp(value, 1, 100));
    }

    /// <summary>D2: intake records and photos older than this many days are deleted when the app starts.</summary>
    public int PhotoKeepDays
    {
        get => _preferences.Get(Keys.PhotoKeepDays, DefaultPhotoKeepDays);
        set => _preferences.Set(Keys.PhotoKeepDays, Math.Clamp(value, 1, 365));
    }

    /// <summary>D3: true = GeolocationAccuracy.High, false = Medium.</summary>
    public bool GpsHighAccuracy
    {
        get => _preferences.Get(Keys.GpsHighAccuracy, false);
        set => _preferences.Set(Keys.GpsHighAccuracy, value);
    }

    /// <summary>D3: how long to wait for a GPS fix.</summary>
    public int GpsTimeoutSeconds
    {
        get => _preferences.Get(Keys.GpsTimeoutSeconds, DefaultGpsTimeoutSeconds);
        set => _preferences.Set(Keys.GpsTimeoutSeconds, Math.Clamp(value, 2, 60));
    }

    /// <summary>D3: when no fix arrives in time, use the last known location (marked as such).</summary>
    public bool UseLastKnownLocation
    {
        get => _preferences.Get(Keys.UseLastKnownLocation, false);
        set => _preferences.Set(Keys.UseLastKnownLocation, value);
    }

    /// <summary>
    /// Optional API address for a real phone (for example "http://192.168.1.20:5241/"). Empty = the platform default from
    /// <see cref="ApiEndpoint"/>. Used the next time the app starts.
    /// </summary>
    public string ApiAddressOverride
    {
        get => _preferences.Get(Keys.ApiAddressOverride, "");
        set => _preferences.Set(Keys.ApiAddressOverride, value?.Trim() ?? "");
    }

    private static class Keys
    {
        public const string BagLimit = "branch.bagLimit";
        public const string PhotoMaxSize = "branch.photoMaxSize";
        public const string PhotoQuality = "branch.photoQuality";
        public const string PhotoKeepDays = "branch.photoKeepDays";
        public const string GpsHighAccuracy = "branch.gpsHighAccuracy";
        public const string GpsTimeoutSeconds = "branch.gpsTimeoutSeconds";
        public const string UseLastKnownLocation = "branch.useLastKnownLocation";
        public const string ApiAddressOverride = "branch.apiAddress";
    }
}
