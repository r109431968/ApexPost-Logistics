using System.Collections.ObjectModel;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Shipment details, opened with "shipment-details?trackingNumber=APX-12345678". Only the ID arrives (IQueryAttributable);
/// the shipment and its scans are reloaded from the API every time the page appears, so the page never shows stale data after
/// an edit (decision D6). The counter intake (UC2) is read from the device.
/// </summary>
public sealed partial class ShipmentDetailsViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;
    private readonly INavigationService _navigation;
    private readonly IntakeStore _intakeStore;
    private bool _scansLoaded;

    public ShipmentDetailsViewModel(IShipmentDataService data, AppSession session, INavigationService navigation, IntakeStore intakeStore)
        : base(session)
    {
        _data = data;
        _navigation = navigation;
        _intakeStore = intakeStore;
        TrackingNumber = "";
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    public partial string TrackingNumber { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasShipment))]
    [NotifyCanExecuteChangedFor(nameof(EditCommand), nameof(DeleteCommand), nameof(ReceiveCommand), nameof(LabelCommand))]
    public partial Shipment? Shipment { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIntake))]
    public partial IntakeRecord? Intake { get; private set; }

    public bool HasShipment => Shipment is not null;

    public bool HasIntake => Intake is not null;

    public string Title => TrackingNumber;

    public ObservableCollection<ShipmentScan> Scans { get; } = [];

    public string ScanSummary => !_scansLoaded
        ? "Loading scans…"
        : Scans.Count == 0 ? "No scans yet." : $"{Scans.Count} scan{(Scans.Count == 1 ? "" : "s")}, oldest first";

    public bool ShowCourierNote => Session.Current is { IsAdmin: false };

    public override IAsyncRelayCommand RetryCommand => LoadCommand;

    /// <summary>Simple query parameter: trackingNumber.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var value) && value is string trackingNumber)
            TrackingNumber = TrackingNumbers.Normalise(Uri.UnescapeDataString(trackingNumber));
    }

    protected override void OnBusyChanged()
    {
        EditCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    private bool CanChange() => IsNotBusy && HasShipment;

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LoadAsync()
    {
        if (TrackingNumber.Length == 0)
            return;

        Intake = await _intakeStore.GetForShipmentAsync(TrackingNumber);
        await RunAsync(async () =>
        {
            var shipment = _data.GetShipmentAsync(TrackingNumber);
            var scans = _data.GetScansAsync(TrackingNumber);
            await Task.WhenAll(shipment, scans);

            Shipment = await shipment;
            Scans.Clear();
            foreach (var scan in await scans)
                Scans.Add(scan);
            _scansLoaded = true;
            OnPropertyChanged(nameof(ScanSummary));
        });
    }

    [RelayCommand(CanExecute = nameof(CanChange))]
    private Task EditAsync() => _navigation.GoToAsync(Routes.Edit(TrackingNumber));

    /// <summary>UC2: "Receive at counter".</summary>
    [RelayCommand(CanExecute = nameof(HasShipment))]
    private Task ReceiveAsync() => _navigation.GoToAsync(Routes.IntakeFor(TrackingNumber));

    /// <summary>UC4: the printable label with QR code and Code 128 barcode.</summary>
    [RelayCommand(CanExecute = nameof(HasShipment))]
    private Task LabelAsync() => _navigation.GoToAsync(Routes.LabelFor(TrackingNumber));

    [RelayCommand(CanExecute = nameof(CanChange), AllowConcurrentExecutions = false)]
    private async Task DeleteAsync()
    {
        if (Shipment is not { } shipment)
            return;
        var confirmed = await _navigation.ConfirmAsync(
            "Delete shipment",
            $"Delete {shipment.TrackingNumber} for {shipment.RecipientName}? This cannot be undone.",
            "Delete",
            "Cancel");
        if (!confirmed)
            return;

        if (await RunAsync(() => _data.DeleteShipmentAsync(shipment.TrackingNumber)))
            await _navigation.GoBackAsync();
    }
}
