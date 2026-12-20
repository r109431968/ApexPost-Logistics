using System.Collections.ObjectModel;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One shipment and its scan history: GET /api/v2/shipments/{trackingNumber} and GET .../scans. The page receives the
/// shipment from the list through its constructor (stack navigation), shows it at once, and then reloads both from the API.
/// 404 shows "Shipment not found". Delete asks for confirmation; 403 and 409 from the API are shown as messages.
/// </summary>
public sealed class ShipmentDetailsViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly INavigator _navigator;
    private Shipment _shipment;
    private bool _scansLoaded;

    public ShipmentDetailsViewModel(Shipment shipment, IShipmentDataService data, AppSession session, INavigator navigator)
        : base(session)
    {
        _shipment = shipment;
        _data = data;
        _navigator = navigator;
        LoadCommand = new AsyncRelayCommand(LoadAsync);
        EditCommand = new AsyncRelayCommand(() => _navigator.OpenEditAsync(Shipment), () => IsNotBusy);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsNotBusy);
    }

    public Shipment Shipment
    {
        get => _shipment;
        private set
        {
            if (SetProperty(ref _shipment, value))
                OnPropertyChanged(nameof(Title));
        }
    }

    public string Title => Shipment.TrackingNumber;

    public ObservableCollection<ShipmentScan> Scans { get; } = [];

    public string ScanSummary => !_scansLoaded
        ? "Loading scans…"
        : Scans.Count == 0 ? "No scans yet." : $"{Scans.Count} scan{(Scans.Count == 1 ? "" : "s")}, oldest first";

    /// <summary>A courier only sees their own scans (the API's rule since the Week 6 IDOR fix).</summary>
    public bool ShowCourierNote => Session.Current is { IsAdmin: false };

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand RetryCommand => LoadCommand;

    public AsyncRelayCommand EditCommand { get; }

    public AsyncRelayCommand DeleteCommand { get; }

    protected override void OnBusyChanged()
    {
        EditCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var shipment = _data.GetShipmentAsync(Shipment.TrackingNumber);
        var scans = _data.GetScansAsync(Shipment.TrackingNumber);
        await Task.WhenAll(shipment, scans);

        Shipment = await shipment;
        Scans.Clear();
        foreach (var scan in await scans)
            Scans.Add(scan);

        _scansLoaded = true;
        OnPropertyChanged(nameof(ScanSummary));
    });

    private async Task DeleteAsync()
    {
        var confirmed = await _navigator.ConfirmAsync(
            "Delete shipment",
            $"Delete {Shipment.TrackingNumber} for {Shipment.RecipientName}? This cannot be undone.",
            "Delete",
            "Cancel");
        if (!confirmed)
            return;

        if (await RunAsync(() => _data.DeleteShipmentAsync(Shipment.TrackingNumber)))
            await _navigator.BackToListAsync();
    }
}
