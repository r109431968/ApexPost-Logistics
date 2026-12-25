using ApexPost.Branch.Themes;

namespace ApexPost.Branch.Services;

/// <summary>Light, Dark, or System (follow the device).</summary>
public enum ThemeMode
{
    System,
    Light,
    Dark
}

/// <summary>
/// The theme system (Week 9, Part E).
/// <list type="bullet">
/// <item>The colours that follow the theme live in LightTheme.xaml and DarkTheme.xaml (same keys). Exactly one of them is merged
/// into the application resources; every page uses those colours as {DynamicResource}, so swapping the dictionary recolours
/// every open screen at once.</item>
/// <item>Application.UserAppTheme is set too, so {AppThemeBinding} values and native controls follow the same choice.</item>
/// <item>System mode follows the device live: when the phone switches between light and dark, RequestedThemeChanged fires and
/// the matching dictionary is merged.</item>
/// <item>The choice is remembered with Preferences.</item>
/// </list>
/// </summary>
public sealed class ThemeService
{
    private const string PreferenceKey = "branch.theme";

    private readonly IPreferences _preferences;
    private Application? _application;

    public ThemeService(IPreferences preferences)
    {
        _preferences = preferences;
    }

    public ThemeMode Mode { get; private set; } = ThemeMode.System;

    /// <summary>The theme on screen now (for System mode: the device's theme).</summary>
    public AppTheme EffectiveTheme { get; private set; } = AppTheme.Dark;

    public bool IsDark => EffectiveTheme == AppTheme.Dark;

    public event EventHandler? ThemeChanged;

    /// <summary>Called once by App: applies the saved mode and starts following the device for System mode.</summary>
    public void Initialize(Application application)
    {
        _application = application;
        application.RequestedThemeChanged += (_, e) =>
        {
            if (Mode == ThemeMode.System)
                ApplyColours(e.RequestedTheme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark);
        };
        var saved = _preferences.Get(PreferenceKey, nameof(ThemeMode.System));
        SetMode(Enum.TryParse<ThemeMode>(saved, out var mode) ? mode : ThemeMode.System);
    }

    /// <summary>The sign-in page's button: switches between explicit Light and Dark.</summary>
    public void Toggle() => SetMode(IsDark ? ThemeMode.Light : ThemeMode.Dark);

    public void SetMode(ThemeMode mode)
    {
        if (_application is null)
            return;
        Mode = mode;
        _preferences.Set(PreferenceKey, mode.ToString());
        _application.UserAppTheme = mode switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => AppTheme.Unspecified
        };
        var device = _application.PlatformAppTheme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark;
        ApplyColours(mode switch
        {
            ThemeMode.Light => AppTheme.Light,
            ThemeMode.Dark => AppTheme.Dark,
            _ => device
        });
    }

    private void ApplyColours(AppTheme theme)
    {
        if (_application is null)
            return;
        var merged = _application.Resources.MergedDictionaries;
        var current = merged.FirstOrDefault(dictionary => dictionary is LightTheme or DarkTheme);
        var alreadyShown = theme == AppTheme.Light ? current is LightTheme : current is DarkTheme;
        if (!alreadyShown)
        {
            if (current is not null)
                merged.Remove(current);
            merged.Add(theme == AppTheme.Light ? new LightTheme() : new DarkTheme());
        }
        EffectiveTheme = theme;
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
