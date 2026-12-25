using System.Collections.ObjectModel;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Shipment list: one API page at a time (pageSize 10), status filter chips, search (an exact tracking number opens it, other
/// text filters by city), pull to refresh, Previous/Next. A tap selects an item; EventToCommandBehavior on SelectionChanged
/// runs <see cref="OpenSelectedCommand"/>, which opens "shipment-details?trackingNumber=…".
/// </summary>
public sealed partial class ShipmentsViewModel : ViewModelBase
{
    private const int PageSize = 10;

    private readonly IShipmentDataService _data;
    private readonly INavigationService _navigation;
    private ShipmentStatus? _status;
    private string? _city;
    private int _page = 1;
    private int _totalPages;
    private int _totalCount;
    private bool _hasLoaded;

    public ShipmentsViewModel(IShipmentDataService data, AppSession session, INavigationService navigation)
        : base(session)
    {
        _data = data;
        _navigation = navigation;
        SearchText = "";
        Filters = [new StatusFilterOption(null, "All") { IsSelected = true }];
        foreach (var status in Enum.GetValues<ShipmentStatus>())
            Filters.Add(new StatusFilterOption(status, DisplayText.For(status)));
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<StatusFilterOption> Filters { get; }

    [ObservableProperty]
    public partial string SearchText { get; set; }

    [ObservableProperty]
    public partial Shipment? SelectedShipment { get; set; }

    [ObservableProperty]
    public partial bool IsRefreshing { get; set; }

    public bool HasPrevious => _page > 1;

    public bool HasNext => _page < _totalPages;

    public string PageText => _totalCount == 0
        ? "No shipments"
        : $"Page {_page} of {Math.Max(_totalPages, 1)} · {_totalCount} shipment{(_totalCount == 1 ? "" : "s")}";

    public string FilterText => (_status, _city) switch
    {
        (null, null) => "All shipments",
        ({ } status, null) => $"Status: {DisplayText.For(status)}",
        (null, { } city) => $"City: {city}",
        ({ } status, { } city) => $"Status: {DisplayText.For(status)} · City: {city}"
    };

    public override IAsyncRelayCommand RetryCommand => LoadCommand;

    protected override void OnBusyChanged()
    {
        SearchCommand.NotifyCanExecuteChanged();
        ClearSearchCommand.NotifyCanExecuteChanged();
        FilterCommand.NotifyCanExecuteChanged();
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }

    private bool CanChangePage(bool hasPage) => IsNotBusy && hasPage;

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync() => LoadPageAsync(_page);

    [RelayCommand]
    private async Task RefreshAsync()
    {
        try
        {
            await LoadPageAsync(_page);
        }
        finally
        {
            IsRefreshing = false;
        }
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task SearchAsync()
    {
        var text = SearchText.Trim();
        // A tracking number opens that shipment directly (404 shows "Shipment not found"); anything else filters by city.
        if (text.StartsWith("APX-", StringComparison.OrdinalIgnoreCase))
        {
            Shipment? found = null;
            await RunAsync(async () => found = await _data.GetShipmentAsync(text.ToUpperInvariant()));
            if (found is not null)
                await _navigation.GoToAsync(Routes.Details(found.TrackingNumber));
            return;
        }

        _city = text.Length == 0 ? null : text;
        await LoadPageAsync(1);
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task ClearSearchAsync()
    {
        SearchText = "";
        _city = null;
        await LoadPageAsync(1);
    }

    [RelayCommand(CanExecute = nameof(IsNotBusy))]
    private async Task FilterAsync(StatusFilterOption? option)
    {
        if (option is null)
            return;
        foreach (var filter in Filters)
            filter.IsSelected = ReferenceEquals(filter, option);
        _status = option.Status;
        await LoadPageAsync(1);
    }

    [RelayCommand(CanExecute = nameof(CanGoPrevious))]
    private Task PreviousPageAsync() => LoadPageAsync(_page - 1);

    [RelayCommand(CanExecute = nameof(CanGoNext))]
    private Task NextPageAsync() => LoadPageAsync(_page + 1);

    private bool CanGoPrevious() => CanChangePage(HasPrevious);

    private bool CanGoNext() => CanChangePage(HasNext);

    /// <summary>Runs on the list's SelectionChanged event (EventToCommandBehavior). Passes only the ID to the details page.</summary>
    [RelayCommand]
    private async Task OpenSelectedAsync()
    {
        if (SelectedShipment is not { } shipment)
            return;
        SelectedShipment = null;
        await _navigation.GoToAsync(Routes.Details(shipment.TrackingNumber));
    }

    [RelayCommand]
    private Task NewShipmentAsync() => _navigation.GoToAsync(Routes.Absolute(Routes.NewShipment));

    private async Task LoadPageAsync(int page)
    {
        var loaded = await RunAsync(async () =>
        {
            var result = await _data.GetShipmentsAsync(new ShipmentQuery(Math.Max(page, 1), PageSize, _status, _city));
            // After a delete the last page can become empty: show the page before it instead.
            if (result.Items.Count == 0 && result.Page > 1 && result.TotalCount > 0)
                result = await _data.GetShipmentsAsync(new ShipmentQuery(result.TotalPages, PageSize, _status, _city));

            Shipments.Clear();
            foreach (var shipment in result.Items)
                Shipments.Add(shipment);
            _page = result.Page;
            _totalPages = result.TotalPages;
            _totalCount = result.TotalCount;
        });

        if (loaded || !_hasLoaded)
            ShowPaging();
        _hasLoaded = true;
    }

    private void ShowPaging()
    {
        OnPropertyChanged(nameof(HasPrevious));
        OnPropertyChanged(nameof(HasNext));
        OnPropertyChanged(nameof(PageText));
        OnPropertyChanged(nameof(FilterText));
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
    }
}

/// <summary>One status filter chip. "All" has no status.</summary>
public sealed partial class StatusFilterOption : ObservableObject
{
    public StatusFilterOption(ShipmentStatus? status, string text)
    {
        Status = status;
        Text = text;
    }

    public ShipmentStatus? Status { get; }

    public string Text { get; }

    public bool HasStatus => Status is not null;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }
}
