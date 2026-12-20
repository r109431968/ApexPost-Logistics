using System.Globalization;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Mvvm;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Today's dashboard: four statistic cards from GET /api/v2/shipments with status filters (the list's TotalCount), and quick
/// actions. Loaded every time the page appears, so it always shows the API's current numbers.
/// </summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private const string NoValue = "–";
    private readonly IShipmentDataService _data;
    private string _createdToday = NoValue;
    private string _inTransit = NoValue;
    private string _delivered = NoValue;
    private string _failed = NoValue;
    private string _total = NoValue;
    private string _lastUpdated = "";

    public DashboardViewModel(IShipmentDataService data, AppSession session, INavigator navigator)
        : base(session)
    {
        _data = data;
        LoadCommand = new AsyncRelayCommand(LoadAsync);
        NewShipmentCommand = new AsyncRelayCommand(() => navigator.GoToAsync(Routes.Absolute(Routes.NewShipment)));
        ShipmentsCommand = new AsyncRelayCommand(() => navigator.GoToAsync(Routes.Absolute(Routes.Shipments)));
        SettingsCommand = new AsyncRelayCommand(() => navigator.GoToAsync(Routes.Absolute(Routes.Settings)));
    }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand RetryCommand => LoadCommand;

    public AsyncRelayCommand NewShipmentCommand { get; }

    public AsyncRelayCommand ShipmentsCommand { get; }

    public AsyncRelayCommand SettingsCommand { get; }

    public string Greeting => Session.Current is { } user ? $"Signed in as {user.UserName} ({user.Role})" : "";

    public string CreatedToday
    {
        get => _createdToday;
        private set => SetProperty(ref _createdToday, value);
    }

    public string InTransit
    {
        get => _inTransit;
        private set => SetProperty(ref _inTransit, value);
    }

    public string Delivered
    {
        get => _delivered;
        private set => SetProperty(ref _delivered, value);
    }

    public string Failed
    {
        get => _failed;
        private set => SetProperty(ref _failed, value);
    }

    public string Total
    {
        get => _total;
        private set => SetProperty(ref _total, value);
    }

    public string LastUpdated
    {
        get => _lastUpdated;
        private set => SetProperty(ref _lastUpdated, value);
    }

    private Task LoadAsync() => RunAsync(async () =>
    {
        // Five independent requests, sent together.
        var createdToday = _data.CountCreatedTodayAsync();
        var inTransit = _data.CountShipmentsAsync(ShipmentStatus.InTransit);
        var delivered = _data.CountShipmentsAsync(ShipmentStatus.Delivered);
        var failed = _data.CountShipmentsAsync(ShipmentStatus.Failed);
        var total = _data.CountShipmentsAsync();
        await Task.WhenAll(createdToday, inTransit, delivered, failed, total);

        CreatedToday = Format(await createdToday);
        InTransit = Format(await inTransit);
        Delivered = Format(await delivered);
        Failed = Format(await failed);
        Total = Format(await total);
        LastUpdated = $"Updated at {DateTime.Now:HH:mm}";
    });

    private static string Format(int count) => count.ToString("N0", CultureInfo.CurrentCulture);
}
