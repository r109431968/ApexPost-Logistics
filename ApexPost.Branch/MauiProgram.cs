using ApexPost.Branch.Handlers;
using ApexPost.Branch.Services;
using Microsoft.Maui.Controls.Xaml;

// XAML compilation (XamlC) for every page and view in this assembly: the XAML is checked at build time and turned into IL,
// so a typo in an element or property name is a build error, and pages load faster (no XML parsing at runtime).
[assembly: XamlCompilation(XamlCompilationOptions.Compile)]

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Anything that is not caught elsewhere is written to the error log before the process ends.
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorLog.Write("Unhandled", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => ErrorLog.Write("Unobserved task", e.Exception);

        // Handler customisations change the native views of every Entry and Picker (see HandlerCustomizations).
        HandlerCustomizations.Apply();

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        return builder.Build();
    }
}
