namespace ApexPost.Courier.WinUI;

/// <summary>The WinUI application object (new: the legacy app had no Windows head). It only hands over to the shared MAUI app.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
