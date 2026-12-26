using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Settings. Every option is bound two-way and saved with Preferences as soon as it changes:
/// theme (Light, Dark, System), the dispatch bag limit (D7), photo size and quality and how long photos are kept (D2),
/// GPS accuracy, timeout and the last-known fallback (D3), and an API address for a real phone.
/// </summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly ThemeService _theme;
    private readonly AppSettings _settings;

    public SettingsViewModel(IShipmentDataService data, AppSession session, ThemeService theme, AppSettings settings)
        : base(session)
    {
        _theme = theme;
        _settings = settings;
        DataSource = data.SourceDescription;

        // Start from the saved values (the generated setters below save every later change).
        ThemeMode = theme.Mode;
        BagLimit = settings.BagLimit;
        PhotoSize = PhotoSizes.FirstOrDefault(size => size.Pixels == settings.PhotoMaxSize) ?? PhotoSizes[2];
        PhotoQuality = settings.PhotoQuality;
        PhotoKeepDays = settings.PhotoKeepDays;
        GpsHighAccuracy = settings.GpsHighAccuracy;
        GpsTimeoutSeconds = settings.GpsTimeoutSeconds;
        UseLastKnownLocation = settings.UseLastKnownLocation;
        ApiAddressOverride = settings.ApiAddressOverride;

        // In System mode the device can switch between light and dark while this page is open.
        theme.ThemeChanged += (_, _) => OnPropertyChanged(nameof(ThemeDescription));
    }

    // ------------------------------------------------------------------ theme (RadioButtons, two-way)

    /// <summary>Two-way bound to the RadioButton group's SelectedValue.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ThemeDescription))]
    public partial ThemeMode ThemeMode { get; set; }

    partial void OnThemeModeChanged(ThemeMode value)
    {
        if (_theme.Mode != value)
            _theme.SetMode(value);
        OnPropertyChanged(nameof(ThemeDescription));
    }

    public string ThemeDescription => ThemeMode == ThemeMode.System
        ? $"Follows the device (now {(_theme.IsDark ? "dark" : "light")}) and changes when the device changes."
        : $"Always {ThemeMode.ToString().ToLowerInvariant()}. Every screen changes at once.";

    // ------------------------------------------------------------------ dispatch bag (D7)

    [ObservableProperty]
    public partial int BagLimit { get; set; }

    partial void OnBagLimitChanged(int value) => _settings.BagLimit = value;

    // ------------------------------------------------------------------ photos (D2)

    // A concrete array (not a collection expression for an interface type): CsWinRT1032 on Windows.
    public IReadOnlyList<PhotoSizeOption> PhotoSizes { get; } = new PhotoSizeOption[]
    {
        new(0, "Full camera size"),
        new(2048, "Up to 2048 px"),
        new(1600, "Up to 1600 px"),
        new(1024, "Up to 1024 px"),
        new(800, "Up to 800 px")
    };

    [ObservableProperty]
    public partial PhotoSizeOption PhotoSize { get; set; }

    partial void OnPhotoSizeChanged(PhotoSizeOption value) => _settings.PhotoMaxSize = value.Pixels;

    [ObservableProperty]
    public partial int PhotoQuality { get; set; }

    partial void OnPhotoQualityChanged(int value) => _settings.PhotoQuality = value;

    [ObservableProperty]
    public partial int PhotoKeepDays { get; set; }

    partial void OnPhotoKeepDaysChanged(int value) => _settings.PhotoKeepDays = value;

    // ------------------------------------------------------------------ GPS (D3)

    [ObservableProperty]
    public partial bool GpsHighAccuracy { get; set; }

    partial void OnGpsHighAccuracyChanged(bool value) => _settings.GpsHighAccuracy = value;

    [ObservableProperty]
    public partial int GpsTimeoutSeconds { get; set; }

    partial void OnGpsTimeoutSecondsChanged(int value) => _settings.GpsTimeoutSeconds = value;

    [ObservableProperty]
    public partial bool UseLastKnownLocation { get; set; }

    partial void OnUseLastKnownLocationChanged(bool value) => _settings.UseLastKnownLocation = value;

    // ------------------------------------------------------------------ API address

    public string DataSource { get; }

    [ObservableProperty]
    public partial string ApiAddressOverride { get; set; }

    partial void OnApiAddressOverrideChanged(string value) => _settings.ApiAddressOverride = value;

    // ------------------------------------------------------------------ session

    public string SignedInAs => Session.Current is { } user ? $"{user.UserName} ({user.Role})" : "";

    public string SessionEndsAt => Session.Current is { } user
        ? $"The session ends at {user.ExpiresAtUtc.ToLocalTime():HH:mm} (the token is kept in memory only)."
        : "";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    [RelayCommand]
    private void SignOut() => Session.End(SessionEndReason.SignedOut);
}

/// <summary>One choice of the photo size Picker.</summary>
public sealed record PhotoSizeOption(int Pixels, string Text);
