using ApexPost.Courier.Models;
using ApexPost.Courier.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;

namespace ApexPost.Courier.ViewModels;

/// <summary>
/// One delivery. Was created with <c>new DeliveryDetailsViewModel(delivery)</c> in the page's code-behind; now DI creates it and
/// Shell passes the tracking number as a query parameter (<see cref="IQueryAttributable"/>).
/// The service-locator lookups for the toast and the file share → constructor parameters; the Xamarin message → IMessenger.Send.
/// </summary>
public sealed partial class DeliveryDetailsViewModel(
    IDeliveryStore store,
    IToastService toast,
    IFileShareService fileShare,
    INavigationService navigation,
    IMessenger messenger) : ObservableObject, IQueryAttributable
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanMarkDelivered))]
    [NotifyCanExecuteChangedFor(nameof(MarkDeliveredCommand))]
    [NotifyCanExecuteChangedFor(nameof(ShareCommand))]
    public partial Delivery? Delivery { get; set; }

    public bool CanMarkDelivered => Delivery is { IsDelivered: false };

    private bool HasDelivery => Delivery is not null;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(Routes.TrackingNumber, out var value) && value is string trackingNumber)
            Delivery = store.Find(trackingNumber);
    }

    [RelayCommand(CanExecute = nameof(CanMarkDelivered))]
    private async Task MarkDeliveredAsync()
    {
        if (Delivery is null)
            return;

        Delivery = store.MarkDelivered(Delivery.TrackingNumber) ?? Delivery;

        messenger.Send(new DeliveryCompletedMessage(Delivery.TrackingNumber));
        toast.Show($"{Delivery.TrackingNumber} marked as delivered");

        await navigation.GoBackAsync();
    }

    [RelayCommand(CanExecute = nameof(HasDelivery))]
    private Task ShareAsync()
    {
        if (Delivery is null)
            return Task.CompletedTask;

        var summary =
            $"Tracking number: {Delivery.TrackingNumber}\n" +
            $"Recipient: {Delivery.RecipientName}\n" +
            $"Address: {Delivery.Address}, {Delivery.City}\n" +
            $"Status: {Delivery.Status}\n";

        return fileShare.ShareTextFileAsync($"{Delivery.TrackingNumber}.txt", summary);
    }
}
