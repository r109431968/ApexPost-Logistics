using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC4, the shipment label ("label?trackingNumber=…"): a QR code and a Code 128 barcode of the tracking number, with the
/// recipient city and weight, on a white label that stays white in both themes (a label is paper). Large enough to scan
/// from another device, which also tests UC1 and UC3.
/// </summary>
public sealed partial class LabelViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;

    public LabelViewModel(IShipmentDataService data, AppSession session)
        : base(session)
    {
        _data = data;
        TrackingNumber = "";
        TestText = "";
    }

    /// <summary>
    /// "QR code for any text": draws a QR code on this screen for a value typed here, for scanner tests with values that are
    /// not tracking numbers. It is drawn on the device only and is not saved.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTestText), nameof(TestCodeValue))]
    public partial string TestText { get; set; }

    public bool HasTestText => !string.IsNullOrWhiteSpace(TestText);

    public string TestCodeValue => HasTestText ? TestText.Trim() : "-";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CodeValue))]
    public partial string TrackingNumber { get; private set; }

    /// <summary>The value the QR code and barcode draw. Never empty: the barcode writer refuses empty content.</summary>
    public string CodeValue => TrackingNumber.Length > 0 ? TrackingNumber : "-";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment))]
    public partial Shipment? Shipment { get; private set; }

    public bool HasShipment => Shipment is not null;

    public string PrintedAt => $"Printed {DateTime.Now:dd MMM yyyy, HH:mm}";

    public override IAsyncRelayCommand RetryCommand => AppearingCommand;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var value) && value is string trackingNumber)
            TrackingNumber = TrackingNumbers.Normalise(Uri.UnescapeDataString(trackingNumber));
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        if (TrackingNumber.Length == 0 || Shipment is not null)
            return;
        Shipment? shipment = null;
        if (await RunAsync(async () => shipment = await _data.GetShipmentAsync(TrackingNumber)))
            Shipment = shipment;
    }
}
