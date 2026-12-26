using System.Collections.ObjectModel;
using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>One line of the dispatch bag list (accepted or refused scan), so both groups use one item template.</summary>
public sealed record BagEntry(string TrackingNumber, string Detail, bool IsRejected, DateTimeOffset Time);

/// <summary>A group of the grouped CollectionView: "In the bag" and "Rejected".</summary>
public sealed class BagGroup : ObservableCollection<BagEntry>
{
    public BagGroup(string name, IEnumerable<BagEntry> entries)
        : base(entries)
    {
        Name = name;
    }

    public string Name { get; }

    public string Title => $"{Name} ({Count})";
}

/// <summary>
/// UC3, the dispatch bag: the list of the current bag (grouped: in the bag / rejected), its live count against the limit
/// from Settings, "Scan" (scanner?purpose=bag, continuous) and "Close bag", which passes the whole DispatchBag object to
/// "bag-summary" through ShellNavigationQueryParameters (decision D6).
/// </summary>
public sealed partial class DispatchBagViewModel : ViewModelBase, IQueryAttributable
{
    private readonly DispatchBagService _bag;
    private readonly INavigationService _navigation;

    public DispatchBagViewModel(AppSession session, DispatchBagService bag, INavigationService navigation)
        : base(session)
    {
        _bag = bag;
        _navigation = navigation;
        Refresh();
    }

    public ObservableCollection<BagGroup> Groups { get; } = [];

    public string BagId => _bag.Current.Id;

    public string CountText => $"{_bag.Current.Items.Count} of {_bag.Current.Limit}";

    /// <summary>0–1, for the "bag full" colour converter and the progress bar.</summary>
    public double Fill => _bag.Current.Limit == 0 ? 0 : Math.Min(1, (double)_bag.Current.Items.Count / _bag.Current.Limit);

    public string StartedText => $"Started at {_bag.Current.StartedAt.ToLocalTime():HH:mm}";

    public bool HasItems => _bag.Current.Items.Count > 0;

    public bool HasRejections => _bag.Current.Rejected.Count > 0;

    public string ScanHint => ScannerViewModel.IsCameraSupported
        ? "Scan opens the camera and keeps scanning until you tap Done."
        : "No camera scanning on this device: Scan opens the scanner page with manual entry.";

    /// <summary>The scanner came back (GoToAsync("..", { bagChanged = true })).</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.ContainsKey(QueryKeys.BagChanged))
            Refresh();
    }

    [RelayCommand]
    private void Appearing() => Refresh();

    [RelayCommand]
    private Task ScanAsync() => _navigation.GoToAsync(Routes.ScannerFor(ScanPurposes.Bag));

    [RelayCommand(CanExecute = nameof(HasItems))]
    private async Task CloseBagAsync()
    {
        var closed = _bag.Close();
        Refresh();
        // The complex object travels with this one navigation and is gone afterwards.
        await _navigation.GoToAsync(Routes.BagSummary, new ShellNavigationQueryParameters { [QueryKeys.Bag] = closed });
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        if (!HasItems && !HasRejections)
            return;
        if (await _navigation.ConfirmAsync("Empty the bag", "Remove every scan from this bag?", "Empty", "Cancel"))
        {
            _bag.Clear();
            Refresh();
        }
    }

    private void Refresh()
    {
        _bag.ApplySettings();
        var bag = _bag.Current;
        // Only groups with rows are added: a grouped CollectionView shows its EmptyView only when it has no groups at all.
        Groups.Clear();
        if (bag.Items.Count > 0)
            Groups.Add(new BagGroup("In the bag", bag.Items
                .OrderByDescending(item => item.ScannedAt)
                .Select(item => new BagEntry(item.TrackingNumber, $"{item.RecipientCity} · {item.WeightKg:0.00} kg", false, item.ScannedAt))));
        if (bag.Rejected.Count > 0)
            Groups.Add(new BagGroup("Rejected", bag.Rejected
                .OrderByDescending(scan => scan.ScannedAt)
                .Select(scan => new BagEntry(scan.Value, scan.ReasonText, true, scan.ScannedAt))));

        OnPropertyChanged(nameof(BagId));
        OnPropertyChanged(nameof(CountText));
        OnPropertyChanged(nameof(Fill));
        OnPropertyChanged(nameof(StartedText));
        OnPropertyChanged(nameof(HasItems));
        OnPropertyChanged(nameof(HasRejections));
        CloseBagCommand.NotifyCanExecuteChanged();
    }
}
