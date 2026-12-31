namespace ApexPost.Courier.Services;

/// <summary>Shell navigation. The details page gets only the tracking number and reads the delivery from <see cref="IDeliveryStore"/>.</summary>
public sealed class ShellNavigationService : INavigationService
{
    public Task GoToDeliveryAsync(string trackingNumber) =>
        Shell.Current?.GoToAsync($"{Routes.DeliveryDetails}?{Routes.TrackingNumber}={Uri.EscapeDataString(trackingNumber)}") ?? Task.CompletedTask;

    public Task GoBackAsync() => Shell.Current?.GoToAsync("..") ?? Task.CompletedTask;
}
