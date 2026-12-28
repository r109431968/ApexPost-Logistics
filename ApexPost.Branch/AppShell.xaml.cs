using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

public partial class AppShell : Shell
{
    // Routing.RegisterRoute keeps routes for the whole process and refuses a duplicate, while a new AppShell is created at
    // every sign-in: the static constructor registers them exactly once.
    static AppShell()
    {
        Routing.RegisterRoute(Routes.ShipmentDetails, typeof(ShipmentDetailsPage));
        Routing.RegisterRoute(Routes.ShipmentEdit, typeof(ShipmentEditPage));
        Routing.RegisterRoute(Routes.Scanner, typeof(ScannerPage));
        Routing.RegisterRoute(Routes.Intake, typeof(IntakePage));
        Routing.RegisterRoute(Routes.DispatchBag, typeof(DispatchBagPage));
        Routing.RegisterRoute(Routes.BagSummary, typeof(BagSummaryPage));
        Routing.RegisterRoute(Routes.Label, typeof(LabelPage));
        Routing.RegisterRoute(Routes.CsvImport, typeof(CsvImportPage));
        Routing.RegisterRoute(Routes.BranchFinder, typeof(BranchFinderPage));
        Routing.RegisterRoute(Routes.DayReport, typeof(DayReportPage));
    }

    public AppShell(AppShellViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }

    // Week 9, Android: after a relative route that replaces a page ("../shipment-details?…" from the scanner), the toolbar
    // of the new page showed no back arrow (the Android back button still worked). Giving the page a fresh BackButtonBehavior
    // once the navigation has finished makes Shell draw the toolbar's back button again. No page sets its own behavior.
    protected override void OnNavigated(ShellNavigatedEventArgs args)
    {
        base.OnNavigated(args);
        if (DeviceInfo.Current.Platform != DevicePlatform.Android)
            return;
        if (CurrentPage is { } page && page.Navigation.NavigationStack.Count > 1)
            Dispatcher.Dispatch(() => SetBackButtonBehavior(page, new BackButtonBehavior()));
    }
}
