using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Handlers;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;
using CommunityToolkit.Maui;
using CommunityToolkit.Maui.Storage;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Anything that is not caught elsewhere is written to the error log before the process ends.
        AppDomain.CurrentDomain.UnhandledException += (_, e) => ErrorLog.Write("Unhandled", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) => ErrorLog.Write("Unobserved task", e.Exception);

        // Handler customisations change the native views of every Entry, Picker and ProgressBar (see HandlerCustomizations).
        HandlerCustomizations.Apply();

        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()   // Toolkit behaviors, converters and FileSaver
            .UseBarcodeReader()          // ZXing.Net.Maui: camera scanner and barcode generator (decision D1)
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        var services = builder.Services;

        // Device APIs (MAUI Essentials and the Toolkit), behind their interfaces.
        services.AddSingleton<IPreferences>(Preferences.Default);
        services.AddSingleton<IFileSystem>(FileSystem.Current);
        services.AddSingleton<IMediaPicker>(MediaPicker.Default);
        services.AddSingleton<IGeolocation>(Geolocation.Default);
        services.AddSingleton<IFilePicker>(FilePicker.Default);
        services.AddSingleton<IFileSaver>(FileSaver.Default);
        services.AddSingleton<IVibration>(Vibration.Default);
        services.AddSingleton<IAppInfo>(AppInfo.Current);

        // App services: one instance for the life of the app.
        services.AddSingleton<AppSession>();
        services.AddSingleton<AppSettings>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<INavigationService, ShellNavigationService>();

        // The data service. Week 7 used sample data in memory (InMemoryShipmentDataService); Week 8 switched to the live API
        // by changing only this line. Pages and ViewModels only know IShipmentDataService.
#if BRANCH_SAMPLE_DATA
        // Phone build without the API (dotnet build -p:BranchSampleData=true): the sign-in page says "Sample data on this device".
        services.AddSingleton<IShipmentDataService, InMemoryShipmentDataService>();
#else
        services.AddSingleton<IShipmentDataService, ApiShipmentDataService>();
#endif

        services.AddSingleton<PermissionService>();
        services.AddSingleton<LocationService>();
        services.AddSingleton<PhotoService>();
        services.AddSingleton<IntakeStore>();
        services.AddSingleton<BranchDirectory>();
        services.AddSingleton<DispatchBagService>();
        services.AddSingleton<ScanFeedback>();
        services.AddSingleton<CsvShipmentParser>();

        // Pages and their ViewModels. Shell creates the flyout pages and every registered route through this container, so a
        // page receives its ViewModel in the constructor and the ViewModel receives its services.
        services.AddTransient<SignInPage>().AddTransient<SignInViewModel>();
        services.AddTransient<AppShell>().AddTransient<AppShellViewModel>();
        services.AddTransient<DashboardPage>().AddTransient<DashboardViewModel>();
        services.AddTransient<ShipmentsPage>().AddTransient<ShipmentsViewModel>();
        services.AddTransient<ShipmentDetailsPage>().AddTransient<ShipmentDetailsViewModel>();
        services.AddTransient<ShipmentEditPage>().AddTransient<ShipmentEditViewModel>();
        services.AddTransient<SettingsPage>().AddTransient<SettingsViewModel>();
        services.AddTransient<ScannerPage>().AddTransient<ScannerViewModel>();
        services.AddTransient<IntakePage>().AddTransient<IntakeViewModel>();
        services.AddTransient<DispatchBagPage>().AddTransient<DispatchBagViewModel>();
        services.AddTransient<BagSummaryPage>().AddTransient<BagSummaryViewModel>();
        services.AddTransient<LabelPage>().AddTransient<LabelViewModel>();
        services.AddTransient<CsvImportPage>().AddTransient<CsvImportViewModel>();
        services.AddTransient<BranchFinderPage>().AddTransient<BranchFinderViewModel>();
        services.AddTransient<DayReportPage>().AddTransient<DayReportViewModel>();

        return builder.Build();
    }
}
