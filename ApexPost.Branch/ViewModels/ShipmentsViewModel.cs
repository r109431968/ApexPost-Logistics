using System.Collections.ObjectModel;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The shipment list: GET /api/v2/shipments?status=&amp;city=&amp;page=&amp;pageSize=. Status filter chips, a search box (a
/// city, or a tracking number to open directly), Previous/Next paging and pull-to-refresh. A tap on a shipment runs
/// <see cref="OpenShipmentCommand"/> (SelectionChangedCommand), which pushes the details page. The list reloads every time the
/// page appears, so after a save or delete it shows what the API has now.
/// </summary>
public sealed class ShipmentsViewModel : ViewModelBase
{
    private const int PageSize = 10;
    private readonly IShipmentDataService _data;
    private readonly INavigator _navigator;
    private ShipmentStatus? _status;
    private string? _city;
    private int _page = 1;
    private int _totalPages;
    private int _totalCount;
    private string _searchText = "";
    private Shipment? _selectedShipment;
    private bool _isRefreshing;
    private bool _hasLoaded;

    public ShipmentsViewModel(IShipmentDataService data, AppSession session, INavigator navigator)
        : base(session)
    {
        _data = data;
        _navigator = navigator;

        Filters = new ObservableCollection<StatusFilterOption> { new(null, "All") { IsSelected = true } };
        foreach (var status in Enum.GetValues<ShipmentStatus>())
            Filters.Add(new StatusFilterOption(status, DisplayText.For(status)));

        LoadCommand = new AsyncRelayCommand(() => LoadPageAsync(_page));
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        SearchCommand = new AsyncRelayCommand(SearchAsync, () => IsNotBusy);
        ClearSearchCommand = new AsyncRelayCommand(ClearSearchAsync, () => IsNotBusy);
        FilterCommand = new AsyncRelayCommand<StatusFilterOption>(FilterAsync, _ => IsNotBusy);
        PreviousPageCommand = new AsyncRelayCommand(() => LoadPageAsync(_page - 1), () => IsNotBusy && HasPrevious);
        NextPageCommand = new AsyncRelayCommand(() => LoadPageAsync(_page + 1), () => IsNotBusy && HasNext);
        OpenShipmentCommand = new AsyncRelayCommand<Shipment>(OpenShipmentAsync);
        NewShipmentCommand = new AsyncRelayCommand(() => _navigator.GoToAsync(Routes.Absolute(Routes.NewShipment)));
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<StatusFilterOption> Filters { get; }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand RetryCommand => LoadCommand;

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand SearchCommand { get; }

    public AsyncRelayCommand ClearSearchCommand { get; }

    public AsyncRelayCommand<StatusFilterOption> FilterCommand { get; }

    public AsyncRelayCommand PreviousPageCommand { get; }

    public AsyncRelayCommand NextPageCommand { get; }

    public AsyncRelayCommand<Shipment> OpenShipmentCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    /// <summary>Two-way with the search Entry.</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    /// <summary>Two-way with the CollectionView; cleared after a tap so the same shipment can be opened again.</summary>
    public Shipment? SelectedShipment
    {
        get => _selectedShipment;
        set => SetProperty(ref _selectedShipment, value);
    }

    /// <summary>Two-way with the RefreshView.</summary>
    public bool IsRefreshing
    {
        get => _isRefreshing;
        set => SetProperty(ref _isRefreshing, value);
    }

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

    protected override void OnBusyChanged()
    {
        SearchCommand.RaiseCanExecuteChanged();
        ClearSearchCommand.RaiseCanExecuteChanged();
        FilterCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
    }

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
        PreviousPageCommand.RaiseCanExecuteChanged();
        NextPageCommand.RaiseCanExecuteChanged();
    }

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

    private async Task SearchAsync()
    {
        var text = SearchText.Trim();

        // A tracking number opens that shipment directly (404 shows "Shipment not found"); anything else filters by city.
        if (text.StartsWith("APX-", StringComparison.OrdinalIgnoreCase))
        {
            Shipment? found = null;
            await RunAsync(async () => found = await _data.GetShipmentAsync(text.ToUpperInvariant()));
            if (found is not null)
                await _navigator.OpenShipmentAsync(found);
            return;
        }

        _city = text.Length == 0 ? null : text;
        await LoadPageAsync(1);
    }

    private async Task ClearSearchAsync()
    {
        SearchText = "";
        _city = null;
        await LoadPageAsync(1);
    }

    private async Task FilterAsync(StatusFilterOption? option)
    {
        if (option is null)
            return;

        foreach (var filter in Filters)
            filter.IsSelected = ReferenceEquals(filter, option);

        _status = option.Status;
        await LoadPageAsync(1);
    }

    private async Task OpenShipmentAsync(Shipment? shipment)
    {
        if (shipment is null)
            return;

        SelectedShipment = null;
        await _navigator.OpenShipmentAsync(shipment);
    }
}

/// <summary>One status filter chip: "All" (no status) or one status.</summary>
public sealed class StatusFilterOption : ObservableObject
{
    private bool _isSelected;

    public StatusFilterOption(ShipmentStatus? status, string text)
    {
        Status = status;
        Text = text;
    }

    public ShipmentStatus? Status { get; }

    public string Text { get; }

    public bool HasStatus => Status is not null;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetProperty(ref _isSelected, value);
    }
}
