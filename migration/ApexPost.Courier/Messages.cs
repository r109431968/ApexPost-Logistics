namespace ApexPost.Courier;

/// <summary>
/// Sent by the details page when a delivery is marked as delivered, so the list updates that row.
/// Replaces the Xamarin message "DeliveryCompleted" (that messaging class is not public in .NET 10): the message is now a
/// typed record sent with CommunityToolkit.Mvvm's WeakReferenceMessenger.
/// </summary>
public sealed record DeliveryCompletedMessage(string TrackingNumber);
