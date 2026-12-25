using ApexPost.Branch.Services;
using ApexPost.Branch.Views;
using Microsoft.Extensions.DependencyInjection;

namespace ApexPost.Branch;

/// <summary>
/// Starts on the sign-in page and swaps the window's root page: AppShell after sign-in, the sign-in page after Sign out or
/// a 401 ("Session expired"). Every page comes from the dependency-injection container (MauiProgram).
/// </summary>
public partial class App : Application
{
    private readonly IServiceProvider _services;

    public App(IServiceProvider services, AppSession session, ThemeService theme, IntakeStore intakeStore)
    {
        InitializeComponent();
        _services = services;
        theme.Initialize(this);

        session.Started += (_, _) => ShowRoot(() => _services.GetRequiredService<AppShell>());
        session.Ended += (_, _) => ShowRoot(() => _services.GetRequiredService<SignInPage>());

        // D2: old intake records and their photos are deleted at start-up (kept for the number of days in Settings).
        _ = intakeStore.DeleteExpiredAsync();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<SignInPage>()) { Title = "ApexPost Branch" };

    // Changes the root of the window (sign-in page ↔ AppShell). Shell is never put inside a NavigationPage.
    private void ShowRoot(Func<Page> createPage) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Windows.Count > 0)
            Windows[0].Page = createPage();
    });
}
