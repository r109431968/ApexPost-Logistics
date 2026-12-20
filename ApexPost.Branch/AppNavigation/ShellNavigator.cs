using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ApexPost.Branch.Views;

namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// The navigation calls of the app in one place:
/// * flyout pages: absolute routes with Shell.Current.GoToAsync("//shipments") (Stage 3);
/// * list → details → edit: Shell's own stack with Navigation.PushAsync, the shipment passed through the page's
///   ViewModel constructor (Stage 1), and PopAsync / PopToRootAsync to go back.
/// The Shell is never wrapped in a NavigationPage: Shell.Current.Navigation is already a stack.
/// </summary>
public sealed class ShellNavigator : INavigator
{
    private readonly IShipmentDataService _data;
    private readonly AppSession _session;

    public ShellNavigator(IShipmentDataService data, AppSession session)
    {
        _data = data;
        _session = session;
    }

    private static Shell CurrentShell =>
        Shell.Current ?? throw new InvalidOperationException("The app shell is not shown (the user is not signed in).");

    public Task GoToAsync(string route) => CurrentShell.GoToAsync(route);

    public Task OpenShipmentAsync(Shipment shipment) =>
        CurrentShell.Navigation.PushAsync(new ShipmentDetailsPage(new ShipmentDetailsViewModel(shipment, _data, _session, this)));

    public Task OpenEditAsync(Shipment shipment) =>
        CurrentShell.Navigation.PushAsync(new ShipmentEditPage(ShipmentEditViewModel.ForEdit(shipment, _data, _session, this)));

    public Task BackAsync() => CurrentShell.Navigation.PopAsync();

    public Task BackToListAsync() => CurrentShell.Navigation.PopToRootAsync();

    public Task<bool> ConfirmAsync(string title, string message, string accept, string cancel) =>
        CurrentShell.DisplayAlertAsync(title, message, accept, cancel);
}
