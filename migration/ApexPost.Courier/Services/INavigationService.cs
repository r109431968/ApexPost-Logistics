namespace ApexPost.Courier.Services;

/// <summary>Navigation for the view models, so they don't use the obsolete main-page navigation of the legacy app or Shell directly.</summary>
public interface INavigationService
{
    Task GoToDeliveryAsync(string trackingNumber);

    Task GoBackAsync();
}
