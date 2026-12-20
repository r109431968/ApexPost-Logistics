using ApexPost.Branch.Themes;

namespace ApexPost.Branch.Services;

/// <summary>
/// Switches between the light and dark colour sets at runtime. It replaces the theme dictionary in the application's
/// resources; every <c>{DynamicResource}</c> that uses one of its keys updates at once. The choice is remembered in
/// Preferences (a display setting, not a secret). Created once in <see cref="App"/> and passed on to whoever needs it.
/// </summary>
public sealed class ThemeService
{
    private const string PreferenceKey = "branch.theme";
    private readonly Application _application;

    public ThemeService(Application application)
    {
        _application = application;
    }

    /// <summary>The theme in use. Dark is the default.</summary>
    public AppTheme Current { get; private set; } = AppTheme.Dark;

    public bool IsDark => Current == AppTheme.Dark;

    /// <summary>Raised after the colours have been swapped.</summary>
    public event EventHandler? ThemeChanged;

    public void ApplySaved()
    {
        var saved = Preferences.Default.Get(PreferenceKey, nameof(AppTheme.Dark));
        Apply(saved == nameof(AppTheme.Light) ? AppTheme.Light : AppTheme.Dark);
    }

    public void Toggle() => Apply(IsDark ? AppTheme.Light : AppTheme.Dark);

    public void Apply(AppTheme theme)
    {
        var target = theme == AppTheme.Light ? AppTheme.Light : AppTheme.Dark;
        var merged = _application.Resources.MergedDictionaries;

        var previous = merged.FirstOrDefault(dictionary => dictionary is LightTheme or DarkTheme);
        if (previous is not null)
            merged.Remove(previous);
        merged.Add(target == AppTheme.Light ? new LightTheme() : new DarkTheme());

        // The native parts (Windows title bar and text boxes, Android pickers and dialogs) follow the same theme.
        _application.UserAppTheme = target;

        Current = target;
        Preferences.Default.Set(PreferenceKey, target.ToString());
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }
}
