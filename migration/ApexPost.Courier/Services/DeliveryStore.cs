using System.Text.Json;
using ApexPost.Courier.Models;

namespace ApexPost.Courier.Services;

/// <summary>
/// Was a static class reading an EmbeddedResource with Newtonsoft.Json. Now an instance registered in MauiProgram (a singleton,
/// because it holds the day's list for both pages) that reads the MAUI asset through <see cref="IFileSystem"/>.
/// </summary>
public sealed class DeliveryStore(IFileSystem fileSystem) : IDeliveryStore
{
    private const string FileName = "deliveries.json";

    // Same as the legacy code: a short wait so the loading spinner is visible, as if the list came from the network.
    private static readonly TimeSpan SimulatedNetworkDelay = TimeSpan.FromMilliseconds(800);

    private List<Delivery> _deliveries = [];

    public async Task<IReadOnlyList<Delivery>> LoadTodayAsync(CancellationToken cancellationToken = default)
    {
        await Task.Delay(SimulatedNetworkDelay, cancellationToken);

        await using var stream = await fileSystem.OpenAppPackageFileAsync(FileName);
        var items = await JsonSerializer.DeserializeAsync(stream, DeliveryJsonContext.Default.ListDelivery, cancellationToken) ?? [];

        _deliveries = [.. items.OrderBy(d => d.DueBy)];
        return _deliveries;
    }

    public Delivery? Find(string trackingNumber) => _deliveries.Find(d => d.TrackingNumber == trackingNumber);

    public Delivery? MarkDelivered(string trackingNumber)
    {
        var index = _deliveries.FindIndex(d => d.TrackingNumber == trackingNumber);
        if (index < 0)
            return null;

        var updated = _deliveries[index] with { Status = DeliveryStatus.Delivered };
        _deliveries[index] = updated;
        return updated;
    }
}
