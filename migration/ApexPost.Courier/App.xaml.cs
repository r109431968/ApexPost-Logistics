namespace ApexPost.Courier;

/// <summary>
/// The application. The legacy app set its main page to a NavigationPage in the constructor. That property is obsolete in
/// .NET MAUI, so the first window and its page come from <see cref="CreateWindow"/>.
/// The empty OnStart/OnSleep/OnResume overrides of the legacy app are gone.
/// </summary>
public partial class App : Application
{
    private readonly AppShell _shell;

    public App(AppShell shell)
    {
        InitializeComponent();
        _shell = shell;
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(_shell) { Title = "ApexPost Courier" };
}
