using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC2, counter intake, opened from the details page with "intake?trackingNumber=…":
/// <list type="bullet">
/// <item>a photo of the parcel (MediaPicker), saved under AppDataDirectory, with retake and remove;</item>
/// <item>the condition (Good, Damaged, Wet, Opened) and optional notes, bound two-way;</item>
/// <item>"Mark received here": a GPS fix with a timeout, showing the coordinates, accuracy and time;</item>
/// <item>"Check label": opens "scanner?purpose=intake", which returns the scanned value to this page.</item>
/// </list>
/// Saved on the device (IntakeStore); the details page shows it.
/// </summary>
public sealed partial class IntakeViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;
    private readonly INavigationService _navigation;
    private readonly IntakeStore _store;
    private readonly PhotoService _photos;
    private readonly LocationService _location;
    private readonly PermissionService _permissions;
    private string? _savedPhotoPath;
    private string? _newPhotoPath;
    private bool _loaded;

    public IntakeViewModel(
        IShipmentDataService data,
        AppSession session,
        INavigationService navigation,
        IntakeStore store,
        PhotoService photos,
        LocationService location,
        PermissionService permissions)
        : base(session)
    {
        _data = data;
        _navigation = navigation;
        _store = store;
        _photos = photos;
        _location = location;
        _permissions = permissions;
        TrackingNumber = "";
        Notes = "";
        Condition = ParcelCondition.Good;
    }

    public IReadOnlyList<ParcelCondition> Conditions { get; } = Enum.GetValues<ParcelCondition>();

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial string TrackingNumber { get; private set; }

    [ObservableProperty]
    public partial string? RecipientCity { get; private set; }

    [ObservableProperty]
    public partial ParcelCondition Condition { get; set; }

    [ObservableProperty]
    public partial string Notes { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoto), nameof(PhotoButtonText))]
    [NotifyCanExecuteChangedFor(nameof(RemovePhotoCommand))]
    public partial string? PhotoPath { get; private set; }

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath);

    [ObservableProperty]
    public partial string? PhotoDetails { get; private set; }

    public string PhotoButtonText => _photos.CanUseCamera
        ? (HasPhoto ? "Retake photo" : "Take photo")
        : (HasPhoto ? "Choose another photo" : "Choose a photo file");

    public string PhotoHint => _photos.CanUseCamera
        ? "The photo stays on this device (the API cannot store photos)."
        : "No camera here: choose an existing photo file instead.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Position), nameof(HasFix))]
    public partial GeoFix? Fix { get; private set; }

    /// <summary>For the coordinates converter.</summary>
    public Location? Position => Fix?.Position;

    public bool HasFix => Fix is not null;

    [ObservableProperty]
    public partial bool IsLocating { get; private set; }

    [ObservableProperty]
    public partial string? LocationMessage { get; private set; }

    [ObservableProperty]
    public partial bool CanOpenSettings { get; private set; }

    [ObservableProperty]
    public partial string? LabelCheckText { get; private set; }

    [ObservableProperty]
    public partial bool LabelChecked { get; private set; }

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var tn) && tn is string trackingNumber)
            TrackingNumber = TrackingNumbers.Normalise(Uri.UnescapeDataString(trackingNumber));

        // The scanner (scanner?purpose=intake) came back with the scanned value.
        if (query.TryGetValue(QueryKeys.ScanResult, out var scanned) && scanned is string value)
        {
            LabelChecked = string.Equals(value, TrackingNumber, StringComparison.OrdinalIgnoreCase);
            LabelCheckText = LabelChecked
                ? $"Label checked: {value} matches."
                : $"Label shows {value}, but this intake is for {TrackingNumber}. Check the parcel.";
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        if (_loaded || TrackingNumber.Length == 0)
            return;
        _loaded = true;

        // An earlier intake of this parcel fills the form, so the user can update it.
        if (await _store.GetForShipmentAsync(TrackingNumber) is { } existing)
        {
            Condition = existing.Condition;
            Notes = existing.Notes ?? "";
            PhotoPath = _savedPhotoPath = existing.PhotoPath;
            PhotoDetails = existing.PhotoBytes is { } bytes ? $"Saved earlier · {SavedPhoto.FormatSize(bytes)}" : null;
            LabelChecked = existing.LabelChecked;
            if (existing.HasLocation)
                Fix = new GeoFix(existing.Latitude!.Value, existing.Longitude!.Value, existing.AccuracyMetres,
                    (existing.LocationTime ?? existing.ReceivedAt).ToLocalTime(), TimeSpan.Zero, existing.LocationFromLastKnown, HighAccuracy: false);
        }

        Shipment? shipment = null;
        if (await RunAsync(async () => shipment = await _data.GetShipmentAsync(TrackingNumber)) && shipment is not null)
            RecipientCity = shipment.RecipientCity;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TakePhotoAsync()
    {
        ClearError();
        var result = _photos.CanUseCamera
            ? await _photos.TakeAsync(TrackingNumber)
            : await _photos.PickAsync(TrackingNumber);

        CanOpenSettings = result.Permission is PermissionOutcome.Denied or PermissionOutcome.DeniedPermanently;
        if (result.Problem is { } problem)
            ShowError(problem);
        if (result.Photo is not { } photo)
            return;

        DeleteUnsavedPhoto();   // retake: the previous unsaved photo is not needed any more
        _newPhotoPath = photo.Path;
        PhotoPath = photo.Path;
        PhotoDetails = photo.Details;
    }

    private bool CanRemovePhoto() => HasPhoto;

    [RelayCommand(CanExecute = nameof(CanRemovePhoto))]
    private void RemovePhoto()
    {
        DeleteUnsavedPhoto();
        PhotoPath = null;
        PhotoDetails = null;
    }

    /// <summary>"Mark received here": one GPS fix with the accuracy and timeout from Settings (decision D3).</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task MarkReceivedHereAsync()
    {
        IsLocating = true;
        LocationMessage = "Getting a GPS fix…";
        try
        {
            var result = await _location.GetFixAsync();
            CanOpenSettings = result.Problem is LocationProblem.PermissionDenied or LocationProblem.PermissionDeniedPermanently;
            if (result.Fix is { } fix)
            {
                Fix = fix;
                LocationMessage = fix.Details;
            }
            else
            {
                LocationMessage = LocationService.MessageFor(result.Problem);
            }
        }
        finally
        {
            IsLocating = false;
        }
    }

    /// <summary>Opens the shared scanner; it comes back with the scanned value (see ApplyQueryAttributes).</summary>
    [RelayCommand]
    private Task CheckLabelAsync() => _navigation.GoToAsync(Routes.ScannerFor(ScanPurposes.Intake));

    [RelayCommand]
    private void OpenSettings() => _permissions.OpenSettings();

    private bool CanSave() => TrackingNumber.Length > 0;

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        var record = new IntakeRecord
        {
            Id = Guid.NewGuid().ToString("N"),
            TrackingNumber = TrackingNumber,
            RecipientCity = RecipientCity,
            Condition = Condition,
            Notes = string.IsNullOrWhiteSpace(Notes) ? null : Notes.Trim(),
            PhotoPath = PhotoPath,
            PhotoBytes = PhotoPath is { } path && File.Exists(path) ? new FileInfo(path).Length : null,
            Latitude = Fix?.Latitude,
            Longitude = Fix?.Longitude,
            AccuracyMetres = Fix?.AccuracyMetres,
            LocationTime = Fix?.Timestamp,
            LocationFromLastKnown = Fix?.FromLastKnown ?? false,
            LabelChecked = LabelChecked,
            ReceivedAt = DateTimeOffset.Now,
            ReceivedBy = Session.Current?.UserName ?? ""
        };

        try
        {
            await _store.SaveAsync(record);
        }
        catch (IOException exception)
        {
            ErrorLog.Write("Intake save", exception);
            ShowError("The intake could not be saved on this device. Check the free space and try again.");
            return;
        }

        _newPhotoPath = null;            // now owned by the saved record
        _savedPhotoPath = record.PhotoPath;
        await _navigation.GoBackAsync(); // the details page shows the intake when it reappears
    }

    private void DeleteUnsavedPhoto()
    {
        if (_newPhotoPath is not null && _newPhotoPath != _savedPhotoPath)
            PhotoService.Delete(_newPhotoPath);
        _newPhotoPath = null;
    }
}
