using Microsoft.UI.Xaml;

namespace ApexPost.Branch.WinUI;

/// <summary>The WinUI application object. It only hands over to the shared MAUI app.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
