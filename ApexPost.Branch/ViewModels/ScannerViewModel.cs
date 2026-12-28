using System.Diagnostics;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>What the scanner frame shows after a scan: a green flash for success, red for a refused scan.</summary>
public enum ScanFlash
{
    None,
    Success,
    Rejected
}

/// <summary>
/// One scanner page for three jobs ("scanner?purpose=find|intake|bag"):
/// <list type="bullet">
/// <item>find (UC1): an existing shipment opens by route, replacing the scanner ("../shipment-details?…"); an unknown one
/// offers "Create shipment" with the tracking number filled in ("../shipment-edit?mode=new&amp;trackingNumber=…").</item>
/// <item>intake (UC2): returns the scanned value to the intake page with GoToAsync("..", parameters).</item>
/// <item>bag (UC3): scans continuously into the dispatch bag, with a live counter; Done goes back with a result.</item>
/// </list>
/// The camera is used on Android only, after the camera permission is granted (asked when the page opens). Otherwise, and on
/// Windows, the manual entry is the fallback. The time from "camera ready" to the first decode is shown (decision D1).
/// </summary>
public sealed partial class ScannerViewModel : ViewModelBase, IQueryAttributable
{
    private static readonly TimeSpan SameCodeQuietTime = TimeSpan.FromSeconds(2.5);

    private readonly IShipmentDataService _data;
    private readonly INavigationService _navigation;
    private readonly DispatchBagService _bag;
    private readonly PermissionService _permissions;
    private readonly ScanFeedback _feedback;
    private readonly Stopwatch _sinceReady = new();
    private string? _lastValue;
    private DateTime _lastValueAt;
    private bool _handlingScan;

    public ScannerViewModel(
        IShipmentDataService data,
        AppSession session,
        INavigationService navigation,
        DispatchBagService bag,
        PermissionService permissions,
        ScanFeedback feedback)
        : base(session)
    {
        _data = data;
        _navigation = navigation;
        _bag = bag;
        _permissions = permissions;
        _feedback = feedback;
        ManualEntry = "";
        StatusText = "Point the camera at the barcode or QR code on the label.";
    }

    /// <summary>Android with a camera that ZXing can use. On Windows the page offers manual entry only (decision D8).</summary>
    public static bool IsCameraSupported =>
        DeviceInfo.Current.Platform == DevicePlatform.Android && ZXing.Net.Maui.BarcodeScanning.IsSupported;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(IsBagMode), nameof(IsFindMode), nameof(Instructions))]
    public partial ScanPurposes Purpose { get; private set; }

    public bool IsBagMode => Purpose == ScanPurposes.Bag;

    public bool IsFindMode => Purpose == ScanPurposes.Find;

    public string Title => Purpose switch
    {
        ScanPurposes.Intake => "Check the label",
        ScanPurposes.Bag => "Scan into the bag",
        _ => "Scan to find"
    };

    public string Instructions => Purpose switch
    {
        ScanPurposes.Intake => "Scan the label on the parcel you are receiving.",
        ScanPurposes.Bag => "Scan one parcel after another. Each one is checked and added to the bag.",
        _ => "Scan a label to open the shipment."
    };

    /// <summary>True when the camera preview is shown (Android, permission granted).</summary>
    [ObservableProperty]
    public partial bool IsCameraOn { get; private set; }

    [ObservableProperty]
    public partial bool IsDetecting { get; private set; }

    [ObservableProperty]
    public partial bool IsTorchOn { get; set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SubmitManualCommand))]
    public partial string ManualEntry { get; set; }

    [ObservableProperty]
    public partial string StatusText { get; private set; }

    [ObservableProperty]
    public partial ScanFlash Flash { get; private set; }

    /// <summary>Decision D1 evidence: "Decoded in 0.84 s".</summary>
    [ObservableProperty]
    public partial string? DecodeTime { get; private set; }

    /// <summary>UC1: set when the scanned tracking number is not in the API; shows "Create shipment".</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNotFound))]
    public partial string? NotFoundTrackingNumber { get; private set; }

    public bool HasNotFound => NotFoundTrackingNumber is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPermissionMessage))]
    public partial string? PermissionMessage { get; private set; }

    public bool HasPermissionMessage => !string.IsNullOrEmpty(PermissionMessage);

    [ObservableProperty]
    public partial bool CanOpenSettings { get; private set; }

    public string BagCounterText => $"{_bag.Current.Items.Count} of {_bag.Current.Limit}";

    public double BagFill => _bag.Current.Limit == 0 ? 0 : (double)_bag.Current.Items.Count / _bag.Current.Limit;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.Purpose, out var value) && value is string text
            && Enum.TryParse<ScanPurposes>(text, ignoreCase: true, out var purpose))
            Purpose = purpose;
    }

    /// <summary>EventToCommandBehavior on Appearing: asks for the camera at the moment it is needed (decision D4).</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        _bag.ApplySettings();
        OnPropertyChanged(nameof(BagCounterText));
        OnPropertyChanged(nameof(BagFill));
        if (!IsCameraSupported)
        {
            PermissionMessage = "Camera scanning is not available on this device. Type the tracking number below instead.";
            CanOpenSettings = false;
            StatusText = "Manual entry";
            return;
        }

        var outcome = await _permissions.RequestCameraAsync();
        if (outcome != PermissionOutcome.Granted)
        {
            IsCameraOn = false;
            PermissionMessage = PermissionService.MessageFor(outcome, "the camera to scan labels", "You can type the tracking number below instead.");
            CanOpenSettings = outcome is PermissionOutcome.Denied or PermissionOutcome.DeniedPermanently;
            StatusText = "Manual entry";
            return;
        }

        PermissionMessage = null;
        CanOpenSettings = false;
        IsCameraOn = true;
        StartDetecting();
    }

    [RelayCommand]
    private void Disappearing()
    {
        IsDetecting = false;
        IsTorchOn = false;
    }

    /// <summary>What the camera decoded last, with its format: "Last scan: APX-10000001 (Code128)".</summary>
    [ObservableProperty]
    public partial string? LastScan { get; private set; }

    /// <summary>Called by the page when the camera decodes a barcode (on a camera thread).</summary>
    public void OnBarcodeDetected(string value, string format)
    {
        var now = DateTime.UtcNow;
        if (_handlingScan || (value == _lastValue && now - _lastValueAt < SameCodeQuietTime))
            return;
        _lastValue = value;
        _lastValueAt = now;
        var decodeTime = _sinceReady.IsRunning ? $"Decoded in {_sinceReady.Elapsed.TotalSeconds:0.00} s" : null;
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            DecodeTime = decodeTime;
            LastScan = $"Last scan: {value} ({format}, camera)";
            await HandleScanAsync(value);
        });
    }

    private bool CanSubmitManual() => TrackingNumbers.IsValid(TrackingNumbers.Normalise(ManualEntry));

    [RelayCommand(CanExecute = nameof(CanSubmitManual), AllowConcurrentExecutions = false)]
    private async Task SubmitManualAsync()
    {
        var value = ManualEntry;
        ManualEntry = "";
        LastScan = $"Last entry: {TrackingNumbers.Normalise(value)} (typed)";
        await HandleScanAsync(value);
    }

    [RelayCommand]
    private void ToggleTorch() => IsTorchOn = !IsTorchOn;

    [RelayCommand]
    private void ScanAgain()
    {
        NotFoundTrackingNumber = null;
        ClearError();
        StatusText = Instructions;
        StartDetecting();
    }

    /// <summary>UC1: "Create shipment" replaces the scanner with the create form, tracking number filled in.</summary>
    [RelayCommand]
    private Task CreateShipmentAsync() => NotFoundTrackingNumber is { } trackingNumber
        ? _navigation.GoToAsync(Routes.Replace(Routes.Create(trackingNumber)))
        : Task.CompletedTask;

    /// <summary>Bag mode: back to the dispatch bag page, with a result telling it to refresh.</summary>
    [RelayCommand]
    private Task DoneAsync() => _navigation.GoBackAsync(new ShellNavigationQueryParameters { [QueryKeys.BagChanged] = true });

    [RelayCommand]
    private void OpenSettings() => _permissions.OpenSettings();

    private void StartDetecting()
    {
        if (!IsCameraOn)
            return;
        IsDetecting = true;
        _sinceReady.Restart();
    }

    private async Task HandleScanAsync(string rawValue)
    {
        if (_handlingScan)
            return;
        _handlingScan = true;
        try
        {
            var value = TrackingNumbers.Normalise(rawValue);
            switch (Purpose)
            {
                case ScanPurposes.Intake:
                    IsDetecting = false;
                    ShowFlash(ScanFlash.Success);
                    _feedback.Success();
                    await _navigation.GoBackAsync(new ShellNavigationQueryParameters { [QueryKeys.ScanResult] = value });
                    break;
                case ScanPurposes.Bag:
                    await AddToBagAsync(value);
                    break;
                default:
                    await FindAsync(value);
                    break;
            }
        }
        finally
        {
            _handlingScan = false;
        }
    }

    private async Task FindAsync(string value)
    {
        NotFoundTrackingNumber = null;
        if (!TrackingNumbers.IsValid(value))
        {
            Reject($"\"{value}\" is not an ApexPost tracking number.");
            return;
        }

        IsDetecting = false;
        Shipment? found = null;
        var ok = await RunAsync(
            async () => found = await _data.GetShipmentAsync(value),
            error =>
            {
                if (error.Kind != DataErrorKind.NotFound)
                    return false;
                NotFoundTrackingNumber = value;
                return true;
            });

        if (ok && found is not null)
        {
            ShowFlash(ScanFlash.Success);
            _feedback.Success();
            StatusText = $"Found {found.TrackingNumber}";
            await _navigation.GoToAsync(Routes.Replace(Routes.Details(found.TrackingNumber)));
            return;
        }

        if (NotFoundTrackingNumber is not null)
        {
            Reject($"{value} is not in the system yet.", restartCamera: false);
            return;
        }

        StartDetecting();   // network or other error: the banner shows it, scanning goes on
    }

    private async Task AddToBagAsync(string value)
    {
        BagScanOutcome? outcome = null;
        await RunAsync(async () => outcome = await _bag.AddAsync(value));
        OnPropertyChanged(nameof(BagCounterText));
        OnPropertyChanged(nameof(BagFill));
        if (outcome is null)
            return;   // network or session error, shown by RunAsync

        if (outcome.IsAdded)
        {
            ShowFlash(ScanFlash.Success);
            _feedback.Success();
            StatusText = outcome.Message;
            _sinceReady.Restart();
        }
        else
        {
            Reject(outcome.Message);
        }

        if (_bag.Current.IsFull)
        {
            IsDetecting = false;
            StatusText = $"The bag is full ({_bag.Current.Limit}). Tap Done and close the bag.";
        }
    }

    private void Reject(string message, bool restartCamera = true)
    {
        ShowFlash(ScanFlash.Rejected);
        _feedback.Rejected();
        StatusText = message;
        if (restartCamera)
            StartDetecting();
    }

    private async void ShowFlash(ScanFlash flash)
    {
        Flash = flash;
        await Task.Delay(800);
        if (Flash == flash)
            Flash = ScanFlash.None;
    }
}
