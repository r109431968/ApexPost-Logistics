using ApexPost.Branch.Services;
using Microsoft.UI.Xaml;

namespace ApexPost.Branch.WinUI;

/// <summary>The WinUI application object. It only hands over to the shared MAUI app.</summary>
public partial class App : MauiWinUIApplication
{
    public App()
    {
        InitializeComponent();

        // WinUI reports errors in its own callbacks (layout, templates, handlers) here. Without this, an unpackaged app just
        // closes and Event Viewer only shows code 0xc000027b in Microsoft.UI.Xaml.dll.
        UnhandledException += (_, e) => ErrorLog.Write("WinUI", e.Exception, e.Message);
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
