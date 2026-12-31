using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

/// <summary>Today's deliveries, loaded from the file shipped with the app and kept in memory while the app runs.</summary>
public interface IDeliveryStore
{
    /// <summary>Reads deliveries.json again (pull to refresh), sorted by due time. Statuses go back to the file's values, as in the legacy app.</summary>
    Task<IReadOnlyList<Delivery>> LoadTodayAsync(CancellationToken cancellationToken = default);

    Delivery? Find(string trackingNumber);

    /// <summary>Sets the status to Delivered and returns the updated delivery, or null when the tracking number is unknown.</summary>
    Delivery? MarkDelivered(string trackingNumber);
}
