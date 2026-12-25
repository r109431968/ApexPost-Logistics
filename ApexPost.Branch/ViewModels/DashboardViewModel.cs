using System.Globalization;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Today's dashboard: four statistic cards from GET /api/v2/shipments with status filters (the list's TotalCount), and quick
/// actions, including the Week 9 tools. Loaded every time the page appears (EventToCommandBehavior on Appearing).
/// </summary>
public sealed partial class DashboardViewModel : ViewModelBase
{
    private const string NoValue = "–";

    private readonly IShipmentDataService _data;
    private readonly INavigationService _navigation;

    public DashboardViewModel(IShipmentDataService data, AppSession session, INavigationService navigation)
        : base(session)
    {
        _data = data;
        _navigation = navigation;
        CreatedToday = NoValue;
        InTransit = NoValue;
        Delivered = NoValue;
        Failed = NoValue;
        Total = NoValue;
        LastUpdated = "";
    }

    public string Greeting => Session.Current is { } user ? $"Signed in as {user.UserName} ({user.Role})" : "";

    [ObservableProperty]
    public partial string CreatedToday { get; private set; }

    [ObservableProperty]
    public partial string InTransit { get; private set; }

    [ObservableProperty]
    public partial string Delivered { get; private set; }

    [ObservableProperty]
    public partial string Failed { get; private set; }

    [ObservableProperty]
    public partial string Total { get; private set; }

    [ObservableProperty]
    public partial string LastUpdated { get; private set; }

    public override IAsyncRelayCommand RetryCommand => LoadCommand;

    [RelayCommand(AllowConcurrentExecutions = false)]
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

    // Quick actions. Flyout pages are absolute routes; the Week 9 tools are registered routes pushed on top.
    [RelayCommand]
    private Task NewShipmentAsync() => _navigation.GoToAsync(Routes.Absolute(Routes.NewShipment));

    [RelayCommand]
    private Task ShipmentsAsync() => _navigation.GoToAsync(Routes.Absolute(Routes.Shipments));

    [RelayCommand]
    private Task SettingsAsync() => _navigation.GoToAsync(Routes.Absolute(Routes.Settings));

    [RelayCommand]
    private Task ScanAsync() => _navigation.GoToAsync(Routes.ScannerFor(ScanPurposes.Find));

    [RelayCommand]
    private Task DispatchBagAsync() => _navigation.GoToAsync(Routes.DispatchBag);

    [RelayCommand]
    private Task CsvImportAsync() => _navigation.GoToAsync(Routes.CsvImport);

    [RelayCommand]
    private Task BranchFinderAsync() => _navigation.GoToAsync(Routes.BranchFinder);

    [RelayCommand]
    private Task DayReportAsync() => _navigation.GoToAsync(Routes.DayReport);

    private static string Format(int count) => count.ToString("N0", CultureInfo.CurrentCulture);
}
