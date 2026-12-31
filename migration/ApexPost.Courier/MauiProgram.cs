using CommunityToolkit.Maui;

namespace ApexPost.Courier;

/// <summary>
/// Start-up of the app. In Xamarin this was MainActivity.OnCreate: Forms.Init, Xamarin.Essentials Platform.Init,
/// UserDialogs.Init and LoadApplication(new App()). In .NET MAUI the platform heads only call CreateMauiApp().
/// </summary>
public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit(options =>
            {
#if WINDOWS
                // The toolkit's Toast is a Windows app notification; this registers the notification manager it needs.
                options.SetShouldEnableSnackbarOnWindows(true);
#endif
            })
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton<AppShell>();

        return builder.Build();
    }
}
