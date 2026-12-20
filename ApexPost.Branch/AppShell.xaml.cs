using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch;

/// <summary>
/// The window root after a successful sign-in. The pages need their ViewModel in the constructor (no DI container), so the
/// ShellContents get their page here instead of a DataTemplate. A new AppShell is made for every sign-in, so nothing from the
/// previous user stays on screen.
/// </summary>
public partial class AppShell : Shell
{
    public AppShell(IShipmentDataService data, AppSession session, ThemeService theme, INavigator navigator)
    {
        InitializeComponent();
        BindingContext = new AppShellViewModel(session);

        DashboardContent.Content = new DashboardPage(new DashboardViewModel(data, session, navigator));
        ShipmentsContent.Content = new ShipmentsPage(new ShipmentsViewModel(data, session, navigator));
        NewShipmentContent.Content = new ShipmentEditPage(ShipmentEditViewModel.ForNew(data, session, navigator));
        SettingsContent.Content = new SettingsPage(new SettingsViewModel(data, session, theme));
    }
}
