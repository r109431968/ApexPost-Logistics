using ApexPost.Courier.Services;
using ApexPost.Courier.ViewModels;
using ApexPost.Courier.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier;

/// <summary>
/// Start-up of the app. In Xamarin this was MainActivity.OnCreate: Forms.Init, Xamarin Essentials Platform.Init,
/// UserDialogs.Init and LoadApplication(new App()). In .NET MAUI the platform heads only call CreateMauiApp().
/// Every service is registered here and handed out through constructors; there is no service locator.
/// Why each lifetime was chosen is in WEEK10-DESIGN.md (F-4).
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

        var services = builder.Services;

        // .NET MAUI platform APIs (Xamarin Essentials before), as interfaces so the classes above them can be tested.
        services.AddSingleton<IDeviceInfo>(DeviceInfo.Current);
        services.AddSingleton<IFileSystem>(FileSystem.Current);
        services.AddSingleton<IConnectivity>(Connectivity.Current);
        services.AddSingleton<IShare>(Share.Default);

        // Messaging (the Xamarin messaging class before): one messenger for the app.
        services.AddSingleton<IMessenger>(WeakReferenceMessenger.Default);

        // App services. The three platform services were found by the Xamarin service locator before.
        services.AddSingleton<IDeliveryStore, DeliveryStore>();
        services.AddSingleton<IToastService, ToastService>();
        services.AddSingleton<IDeviceInfoService, DeviceInfoService>();
        services.AddSingleton<IFileShareService, FileShareService>();
        services.AddSingleton<INavigationService, ShellNavigationService>();

        // Shell, pages and view models. Shell creates DeliveriesPage (ShellContent) and DeliveryDetailsPage (route) from here.
        services.AddSingleton<AppShell>();
        services.AddTransient<DeliveriesPage>();
        services.AddTransient<DeliveriesViewModel>();
        services.AddTransient<DeliveryDetailsPage>();
        services.AddTransient<DeliveryDetailsViewModel>();

        return builder.Build();
    }
}
