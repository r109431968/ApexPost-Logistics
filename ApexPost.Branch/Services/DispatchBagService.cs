using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public enum BagScanResult
{
    Added,
    Duplicate,
    Unknown,
    BagFull,
    NotATrackingNumber
}

public sealed record BagScanOutcome(BagScanResult Result, string Message)
{
    public bool IsAdded => Result == BagScanResult.Added;
}

/// <summary>
/// The dispatch bag being filled (UC3). It lives here, not in a page, because two pages work on it: the dispatch bag page
/// (the list) and the scanner page in bag mode (continuous scanning). The rules are decision D7:
/// <list type="number">
/// <item>Not "APX-" and 8 digits → rejected without calling the API.</item>
/// <item>Already in the bag → rejected as a duplicate (with feedback).</item>
/// <item>The bag is at its limit (Settings) → rejected; the user closes the bag and starts a new one.</item>
/// <item>The API does not know the tracking number (404) → rejected as unknown.</item>
/// </list>
/// A network or session error is not a rejection: it goes up to the ViewModel, which shows it.
/// </summary>
public sealed class DispatchBagService
{
    private readonly IShipmentDataService _data;
    private readonly AppSettings _settings;

    public DispatchBagService(IShipmentDataService data, AppSettings settings)
    {
        _data = data;
        _settings = settings;
        Current = DispatchBag.Start(settings.BagLimit);
    }

    public DispatchBag Current { get; private set; }

    public event EventHandler? Changed;

    public async Task<BagScanOutcome> AddAsync(string scannedValue, CancellationToken cancellationToken = default)
    {
        // The bag's time starts with its first scan, not when the app opened (the summary shows how long the bag took).
        if (Current.Items.Count == 0 && Current.Rejected.Count == 0)
            Current = DispatchBag.Start(_settings.BagLimit);

        var value = TrackingNumbers.Normalise(scannedValue);
        if (!TrackingNumbers.IsValid(value))
            return Reject(value, RejectReason.NotATrackingNumber, BagScanResult.NotATrackingNumber, $"{value}: not an ApexPost tracking number");
        if (Current.Contains(value))
            return Reject(value, RejectReason.Duplicate, BagScanResult.Duplicate, $"{value} is already in the bag");
        if (Current.IsFull)
            return Reject(value, RejectReason.BagFull, BagScanResult.BagFull, $"The bag is full ({Current.Limit}). Close it and start a new one.");

        try
        {
            var shipment = await _data.GetShipmentAsync(value, cancellationToken);
            Current.Items.Add(new BagItem(shipment.TrackingNumber, shipment.RecipientCity, shipment.WeightKg, DateTimeOffset.Now));
            Changed?.Invoke(this, EventArgs.Empty);
            return new BagScanOutcome(BagScanResult.Added, $"{shipment.TrackingNumber} added · {Current.Items.Count} of {Current.Limit}");
        }
        catch (DataServiceException error) when (error.Kind == DataErrorKind.NotFound)
        {
            return Reject(value, RejectReason.Unknown, BagScanResult.Unknown, $"{value}: unknown shipment");
        }
    }

    /// <summary>A bag limit changed in Settings applies at once while the bag is still empty, otherwise to the next bag.</summary>
    public void ApplySettings()
    {
        if (Current.Items.Count == 0 && Current.Rejected.Count == 0 && Current.Limit != _settings.BagLimit)
            Current = DispatchBag.Start(_settings.BagLimit);
    }

    /// <summary>Closes the bag and starts an empty one. The closed bag goes to the summary page.</summary>
    public DispatchBag Close()
    {
        var closed = Current;
        closed.ClosedAt = DateTimeOffset.Now;
        Current = DispatchBag.Start(_settings.BagLimit);
        Changed?.Invoke(this, EventArgs.Empty);
        return closed;
    }

    public void Clear()
    {
        Current = DispatchBag.Start(_settings.BagLimit);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private BagScanOutcome Reject(string value, RejectReason reason, BagScanResult result, string message)
    {
        Current.Rejected.Add(new RejectedScan(value.Length == 0 ? "(empty)" : value, reason, DateTimeOffset.Now));
        Changed?.Invoke(this, EventArgs.Empty);
        return new BagScanOutcome(result, message);
    }
}
