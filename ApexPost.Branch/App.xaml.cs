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
    // Ending a session can happen in the middle of a Shell navigation: a page that opens gets a 401, or the token runs out
    // while the page is being created (Week 9: the label page). On Android, replacing the Shell at that moment crashed in
    // ShellContentFragment.OnCreateView: the fragment of the page being opened was created after the swap, when the old
    // Shell no longer had a handler. So the sign-in page comes back a moment later, after the pending navigation is done.
    private static readonly TimeSpan SignInPageDelay = TimeSpan.FromMilliseconds(600);

    private readonly IServiceProvider _services;
    private readonly AppSession _session;

    public App(IServiceProvider services, AppSession session, ThemeService theme, IntakeStore intakeStore)
    {
        InitializeComponent();
        _services = services;
        _session = session;
        theme.Initialize(this);

        session.Started += (_, _) => ShowRoot(() => _services.GetRequiredService<AppShell>(), TimeSpan.Zero, signedIn: true);
        session.Ended += (_, _) => ShowRoot(() => _services.GetRequiredService<SignInPage>(), SignInPageDelay, signedIn: false);

        // D2: old intake records and their photos are deleted at start-up (kept for the number of days in Settings).
        _ = intakeStore.DeleteExpiredAsync();
    }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<SignInPage>()) { Title = "ApexPost Branch" };

    // Changes the root of the window (sign-in page ↔ AppShell). Shell is never put inside a NavigationPage.
    private void ShowRoot(Func<Page> createPage, TimeSpan delay, bool signedIn) => MainThread.BeginInvokeOnMainThread(async () =>
    {
        if (delay > TimeSpan.Zero)
            await Task.Delay(delay);

        // The session may have changed during the delay; only the latest state decides the root page.
        if (Windows.Count == 0 || _session.IsSignedIn != signedIn)
            return;

        try
        {
            Windows[0].Page = createPage();
        }
        catch (Exception exception)
        {
            ErrorLog.Write("Root page change", exception);
        }
    });
}
