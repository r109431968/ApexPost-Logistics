using ApexPost.Branch.Models;

namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// What a ViewModel may ask for: go to a flyout route, open the details or edit page of a shipment, go back, or ask the user
/// to confirm. ViewModels never create pages themselves; <see cref="ShellNavigator"/> does, with the techniques of the
/// StudentHub stages (absolute Shell routes, and Navigation.PushAsync with the shipment passed through the constructor).
/// </summary>
public interface INavigator
{
    /// <summary>Shell.Current.GoToAsync("//route"), for the flyout pages.</summary>
    Task GoToAsync(string route);

    /// <summary>Navigation.PushAsync(new ShipmentDetailsPage(...)) with the shipment passed through the constructor.</summary>
    Task OpenShipmentAsync(Shipment shipment);

    /// <summary>Navigation.PushAsync(new ShipmentEditPage(...)) with the shipment passed through the constructor.</summary>
    Task OpenEditAsync(Shipment shipment);

    /// <summary>Navigation.PopAsync().</summary>
    Task BackAsync();

    /// <summary>Navigation.PopToRootAsync(): back to the shipment list, which reloads from the API when it appears.</summary>
    Task BackToListAsync();

    /// <summary>A yes/no question, for example before deleting a shipment.</summary>
    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);
}
