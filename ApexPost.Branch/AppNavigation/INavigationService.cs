namespace ApexPost.Branch.AppNavigation;

/// <summary>
/// What ViewModels use to move around and to ask the user something. It wraps Shell, so ViewModels never touch a page:
/// they only name a route and its parameters.
/// </summary>
public interface INavigationService
{
    /// <summary>Navigates to a route URI, for example "shipment-details?trackingNumber=APX-12345678" or "//shipments".</summary>
    Task GoToAsync(string route);

    /// <summary>Navigates and passes objects that live for this one navigation (ShellNavigationQueryParameters).</summary>
    Task GoToAsync(string route, ShellNavigationQueryParameters parameters);

    /// <summary>".." with an optional result for the page underneath (it receives it through IQueryAttributable).</summary>
    Task GoBackAsync(ShellNavigationQueryParameters? result = null);

    Task<bool> ConfirmAsync(string title, string message, string accept, string cancel);

    Task AlertAsync(string title, string message, string cancel = "OK");
}
