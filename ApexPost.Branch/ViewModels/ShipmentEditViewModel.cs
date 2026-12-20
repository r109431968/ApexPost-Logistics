using System.Globalization;
using System.Runtime.CompilerServices;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The create and edit form (one ViewModel, two modes).
/// * Create: POST /api/v2/shipments. Edit: PUT /api/v2/shipments/{trackingNumber} for the details and, when the status
///   Picker changed, PATCH .../status (the API's separate status endpoint, which couriers may also use).
/// * Save can only run when the required fields are filled (CanExecute) and never twice at once. The API stays the judge:
///   its 400 messages appear next to the matching fields; 403, 404 and 409 appear in the banner.
/// * After a successful save or delete the app goes back and the list reloads from the API.
/// </summary>
public sealed class ShipmentEditViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly INavigator _navigator;
    private Shipment? _original;

    private string _trackingNumber = "";
    private string _weightText = "";
    private string _recipientName = "";
    private string _recipientPhone = "";
    private string _recipientAddress = "";
    private string _recipientCity = "";
    private ShipmentStatus _status;

    private string? _trackingNumberError;
    private string? _weightError;
    private string? _recipientNameError;
    private string? _recipientPhoneError;
    private string? _recipientAddressError;
    private string? _recipientCityError;
    private string? _statusError;

    private ShipmentEditViewModel(Shipment? original, IShipmentDataService data, AppSession session, INavigator navigator)
        : base(session)
    {
        _original = original;
        _data = data;
        _navigator = navigator;

        SaveCommand = new AsyncRelayCommand(SaveAsync, CanSave);
        CancelCommand = new AsyncRelayCommand(CancelAsync, () => IsNotBusy);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsNotBusy && !IsNew);

        if (original is not null)
            Fill(original);
    }

    /// <summary>The "New Shipment" flyout page.</summary>
    public static ShipmentEditViewModel ForNew(IShipmentDataService data, AppSession session, INavigator navigator) =>
        new(null, data, session, navigator);

    /// <summary>The edit page, pushed from the details page with the shipment passed through the constructor.</summary>
    public static ShipmentEditViewModel ForEdit(Shipment shipment, IShipmentDataService data, AppSession session, INavigator navigator) =>
        new(shipment ?? throw new ArgumentNullException(nameof(shipment)), data, session, navigator);

    public bool IsNew => _original is null;

    public bool IsEdit => !IsNew;

    public string Title => IsNew ? "New shipment" : $"Edit {_original!.TrackingNumber}";

    public string SaveText => IsNew ? "Create shipment" : "Save changes";

    /// <summary>The statuses for the Picker. Which change is allowed is the API's decision (409 otherwise).</summary>
    public IReadOnlyList<ShipmentStatus> Statuses { get; } = Enum.GetValues<ShipmentStatus>();

    public AsyncRelayCommand SaveCommand { get; }

    public AsyncRelayCommand RetryCommand => SaveCommand;

    public AsyncRelayCommand CancelCommand { get; }

    public AsyncRelayCommand DeleteCommand { get; }

    // ------------------------------------------------------------------ fields (two-way bindings)

    public string TrackingNumber
    {
        get => _trackingNumber;
        set => SetField(ref _trackingNumber, value, () => TrackingNumberError = null);
    }

    public string WeightText
    {
        get => _weightText;
        set => SetField(ref _weightText, value, () => WeightError = null);
    }

    public string RecipientName
    {
        get => _recipientName;
        set => SetField(ref _recipientName, value, () => RecipientNameError = null);
    }

    public string RecipientPhone
    {
        get => _recipientPhone;
        set => SetField(ref _recipientPhone, value, () => RecipientPhoneError = null);
    }

    public string RecipientAddress
    {
        get => _recipientAddress;
        set => SetField(ref _recipientAddress, value, () => RecipientAddressError = null);
    }

    public string RecipientCity
    {
        get => _recipientCity;
        set => SetField(ref _recipientCity, value, () => RecipientCityError = null);
    }

    public ShipmentStatus Status
    {
        get => _status;
        set
        {
            if (SetProperty(ref _status, value))
                StatusError = null;
        }
    }

    // ------------------------------------------------------------------ messages next to the fields

    public string? TrackingNumberError
    {
        get => _trackingNumberError;
        private set => SetProperty(ref _trackingNumberError, value);
    }

    public string? WeightError
    {
        get => _weightError;
        private set => SetProperty(ref _weightError, value);
    }

    public string? RecipientNameError
    {
        get => _recipientNameError;
        private set => SetProperty(ref _recipientNameError, value);
    }

    public string? RecipientPhoneError
    {
        get => _recipientPhoneError;
        private set => SetProperty(ref _recipientPhoneError, value);
    }

    public string? RecipientAddressError
    {
        get => _recipientAddressError;
        private set => SetProperty(ref _recipientAddressError, value);
    }

    public string? RecipientCityError
    {
        get => _recipientCityError;
        private set => SetProperty(ref _recipientCityError, value);
    }

    public string? StatusError
    {
        get => _statusError;
        private set => SetProperty(ref _statusError, value);
    }

    protected override void OnBusyChanged()
    {
        SaveCommand.RaiseCanExecuteChanged();
        CancelCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    // ------------------------------------------------------------------ commands

    // Simple form validation only: every required field has something in it. The API checks the rest (formats, ranges).
    private bool CanSave() =>
        IsNotBusy
        && (!IsNew || !string.IsNullOrWhiteSpace(TrackingNumber))
        && !string.IsNullOrWhiteSpace(WeightText)
        && !string.IsNullOrWhiteSpace(RecipientName)
        && !string.IsNullOrWhiteSpace(RecipientPhone)
        && !string.IsNullOrWhiteSpace(RecipientAddress)
        && !string.IsNullOrWhiteSpace(RecipientCity);

    private async Task SaveAsync()
    {
        ClearFieldErrors();
        if (!TryReadWeight(out var weight))
        {
            WeightError = "Enter the weight in kg as a number, for example 2.5.";
            return;
        }

        var draft = new ShipmentDraft
        {
            TrackingNumber = TrackingNumber.Trim().ToUpperInvariant(),
            WeightKg = weight,
            RecipientName = RecipientName.Trim(),
            RecipientPhone = RecipientPhone.Trim(),
            RecipientAddress = RecipientAddress.Trim(),
            RecipientCity = RecipientCity.Trim()
        };

        var saved = await RunAsync(async () =>
        {
            if (_original is null)
            {
                await _data.CreateShipmentAsync(draft);
                return;
            }

            var current = _original;
            if (DetailsChanged(current, draft))
                current = await _data.UpdateShipmentAsync(current.TrackingNumber, draft);
            if (Status != current.Status)
                current = await _data.ChangeStatusAsync(current.TrackingNumber, Status);
            _original = current;
        }, ShowFieldErrors);

        if (!saved)
            return;

        if (IsNew)
        {
            Clear();
            await _navigator.GoToAsync(Routes.Absolute(Routes.Shipments));
        }
        else
        {
            await _navigator.BackToListAsync();
        }
    }

    private async Task CancelAsync()
    {
        if (IsNew)
        {
            Clear();
            await _navigator.GoToAsync(Routes.Absolute(Routes.Shipments));
        }
        else
        {
            await _navigator.BackAsync();
        }
    }

    private async Task DeleteAsync()
    {
        if (_original is null)
            return;

        var confirmed = await _navigator.ConfirmAsync(
            "Delete shipment",
            $"Delete {_original.TrackingNumber} for {_original.RecipientName}? This cannot be undone.",
            "Delete",
            "Cancel");
        if (!confirmed)
            return;

        if (await RunAsync(() => _data.DeleteShipmentAsync(_original.TrackingNumber)))
            await _navigator.BackToListAsync();
    }

    // ------------------------------------------------------------------ helpers

    private static readonly string[] FormFields =
    [
        ShipmentFields.TrackingNumber, ShipmentFields.WeightKg, ShipmentFields.RecipientName, ShipmentFields.RecipientPhone,
        ShipmentFields.RecipientAddress, ShipmentFields.RecipientCity, ShipmentFields.Status
    ];

    /// <summary>Puts the API's 400 messages next to the matching fields (the keys are the API's property names).</summary>
    private bool ShowFieldErrors(DataServiceException error)
    {
        if (error.Kind != DataErrorKind.Validation)
            return false;

        TrackingNumberError = error.MessageFor(ShipmentFields.TrackingNumber);
        WeightError = error.MessageFor(ShipmentFields.WeightKg);
        RecipientNameError = error.MessageFor(ShipmentFields.RecipientName);
        RecipientPhoneError = error.MessageFor(ShipmentFields.RecipientPhone);
        RecipientAddressError = error.MessageFor(ShipmentFields.RecipientAddress);
        RecipientCityError = error.MessageFor(ShipmentFields.RecipientCity);
        StatusError = error.MessageFor(ShipmentFields.Status);

        // A 400 message for something that has no field on this form still reaches the user, in the banner.
        var otherMessages = error.MessagesNotIn(FormFields);
        ErrorMessage = otherMessages.Count > 0
            ? $"{error.UserMessage} {string.Join(" ", otherMessages)}"
            : error.FieldErrors.Count == 0 && !string.IsNullOrWhiteSpace(error.Detail) ? error.Detail : error.UserMessage;
        return true;
    }

    private void ClearFieldErrors()
    {
        TrackingNumberError = null;
        WeightError = null;
        RecipientNameError = null;
        RecipientPhoneError = null;
        RecipientAddressError = null;
        RecipientCityError = null;
        StatusError = null;
    }

    private bool TryReadWeight(out double weight) =>
        double.TryParse(WeightText.Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out weight)
        || double.TryParse(WeightText.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out weight);

    private static bool DetailsChanged(Shipment original, ShipmentDraft draft) =>
        Math.Abs(original.WeightKg - draft.WeightKg) > 0.0001
        || original.RecipientName != draft.RecipientName
        || original.RecipientPhone != draft.RecipientPhone
        || original.RecipientAddress != draft.RecipientAddress
        || original.RecipientCity != draft.RecipientCity;

    private void Fill(Shipment shipment)
    {
        _trackingNumber = shipment.TrackingNumber;
        _weightText = shipment.WeightKg.ToString("0.##", CultureInfo.CurrentCulture);
        _recipientName = shipment.RecipientName;
        _recipientPhone = shipment.RecipientPhone;
        _recipientAddress = shipment.RecipientAddress;
        _recipientCity = shipment.RecipientCity;
        _status = shipment.Status;
    }

    private void Clear()
    {
        TrackingNumber = "";
        WeightText = "";
        RecipientName = "";
        RecipientPhone = "";
        RecipientAddress = "";
        RecipientCity = "";
        ClearFieldErrors();
        ErrorMessage = null;
    }

    // Sets a form field, removes its old message and lets the Save button re-check its CanExecute.
    private void SetField(ref string field, string value, Action clearError, [CallerMemberName] string? propertyName = null)
    {
        if (!SetProperty(ref field, value ?? "", propertyName))
            return;
        clearError();
        SaveCommand.RaiseCanExecuteChanged();
    }
}
