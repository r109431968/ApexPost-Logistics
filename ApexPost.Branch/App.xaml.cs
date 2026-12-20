using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// Composition root. The shared objects are created once here and passed to pages and ViewModels through their constructors
/// (no DI container, as the assignment asks). App also owns the window root:
/// * start: the sign-in page;
/// * session started (successful sign-in): AppShell;
/// * session ended (Sign out, or any 401 from the API): the sign-in page again, with "Session expired" after a 401.
/// </summary>
public partial class App : Application
{
    private const string SessionExpiredMessage = "Session expired. Please sign in again.";

    private readonly AppSession _session = new();
    private readonly IShipmentDataService _data;
    private readonly ShellNavigator _navigator;

    public App()
    {
        InitializeComponent();

        Theme = new ThemeService(this);
        Theme.ApplySaved();

        // The data service is created once. Week 7 used sample data in memory:
        //     _data = new InMemoryShipmentDataService(_session);
        // Week 8 switched to the live ApexPost API by changing only the line below. No page or ViewModel changed, because both
        // services implement IShipmentDataService and throw the same DataServiceException.
        _data = new ApiShipmentDataService(_session);

        _navigator = new ShellNavigator(_data, _session);
        _session.Started += (_, _) => ShowRoot(() => new AppShell(_data, _session, Theme, _navigator));
        _session.Ended += (_, reason) =>
            ShowRoot(() => CreateSignInPage(reason == SessionEndReason.Expired ? SessionExpiredMessage : null));
    }

    public ThemeService Theme { get; }

    protected override Window CreateWindow(IActivationState? activationState) =>
        new(CreateSignInPage(notice: null)) { Title = "ApexPost Branch" };

    private SignInPage CreateSignInPage(string? notice) => new(new SignInViewModel(_data, _session, Theme, notice));

    // Changes the root of the window (sign-in page ↔ AppShell). Shell is never put inside a NavigationPage.
    private void ShowRoot(Func<Page> createPage) => MainThread.BeginInvokeOnMainThread(() =>
    {
        if (Windows.Count > 0)
            Windows[0].Page = createPage();
    });
}
