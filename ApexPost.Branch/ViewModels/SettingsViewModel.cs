using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Settings: the theme switch (runtime, DynamicResource), the API address in use, the session, and Sign out.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly ThemeService _theme;

    public SettingsViewModel(IShipmentDataService data, AppSession session, ThemeService theme)
        : base(session)
    {
        _theme = theme;
        DataSource = data.SourceDescription;
        SignOutCommand = new RelayCommand(() => Session.End(SessionEndReason.SignedOut));
    }

    /// <summary>Two-way with the Switch: on = dark theme.</summary>
    public bool IsDarkTheme
    {
        get => _theme.IsDark;
        set
        {
            if (value == _theme.IsDark)
                return;
            _theme.Apply(value ? AppTheme.Dark : AppTheme.Light);
            OnPropertyChanged();
            OnPropertyChanged(nameof(ThemeName));
        }
    }

    public string ThemeName => _theme.IsDark ? "Dark" : "Light";

    /// <summary>The API address in use (or "In-memory sample data").</summary>
    public string DataSource { get; }

    public string SignedInAs => Session.Current is { } user ? $"{user.UserName} ({user.Role})" : "";

    public string SessionEndsAt => Session.Current is { } user
        ? $"The session ends at {user.ExpiresAtUtc.ToLocalTime():HH:mm} (the token is kept in memory only)."
        : "";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    public RelayCommand SignOutCommand { get; }
}
