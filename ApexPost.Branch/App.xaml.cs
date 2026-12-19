using ApexPost.Branch.Services;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();

        // Shared objects are created once here and passed to the pages and ViewModels through their constructors
        // (no DI container, as the assignment asks).
        Theme = new ThemeService(this);
        Theme.ApplySaved();
    }

    public ThemeService Theme { get; }

    // The app always starts on the sign-in page. After a successful sign-in the window root becomes AppShell (later step).
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(new SignInPage(Theme)) { Title = "ApexPost Branch" };
}
