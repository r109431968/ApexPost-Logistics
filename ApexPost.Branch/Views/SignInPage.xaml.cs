using ApexPost.Branch.Services;

namespace ApexPost.Branch.Views;

public partial class SignInPage : ContentPage
{
    private readonly ThemeService _theme;

    public SignInPage(ThemeService theme)
    {
        InitializeComponent();
        _theme = theme;
        ShowThemeChoice();
    }

    // Purely visual: switch the colour set and update the button caption.
    private void OnThemeClicked(object? sender, EventArgs e)
    {
        _theme.Toggle();
        ShowThemeChoice();
    }

    private void ShowThemeChoice() => ThemeButton.Text = _theme.IsDark ? "Light theme" : "Dark theme";
}
