using ApexPost.Branch.AppNavigation;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// The summary of a closed dispatch bag. It receives the DispatchBag object itself (ShellNavigationQueryParameters, key "bag"):
/// the bag exists only on the device, so there is no ID to reload it from the API (decision D6).
/// </summary>
public sealed partial class BagSummaryViewModel : ViewModelBase, IQueryAttributable
{
    private readonly INavigationService _navigation;

    public BagSummaryViewModel(AppSession session, INavigationService navigation)
        : base(session)
    {
        _navigation = navigation;
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasBag), nameof(Items), nameof(Headline), nameof(TimesText), nameof(DurationText),
        nameof(ItemCount), nameof(TotalWeightKg), nameof(DuplicatesRejected), nameof(UnknownRejected), nameof(Limit), nameof(Cities))]
    public partial DispatchBag? Bag { get; private set; }

    public bool HasBag => Bag is not null;

    public IReadOnlyList<BagItem> Items => Bag?.Items ?? [];

    public string Headline => Bag is { } bag ? $"Bag {bag.Id} closed" : "No bag";

    public string TimesText => Bag is { } bag
        ? $"{bag.StartedAt.ToLocalTime():HH:mm} – {(bag.ClosedAt ?? DateTimeOffset.Now).ToLocalTime():HH:mm}"
        : "";

    public string DurationText => Bag is { } bag ? $"{(int)bag.Duration.TotalMinutes} min {bag.Duration.Seconds} s" : "";

    /// <summary>Parcels per destination city, most first: what the courier sorts by.</summary>
    public IReadOnlyList<CityCount> Cities => Bag?.Items
        .GroupBy(item => item.RecipientCity)
        .Select(group => new CityCount(group.Key, group.Count()))
        .OrderByDescending(city => city.Count)
        .ThenBy(city => city.City)
        .ToList() ?? [];

    public int ItemCount => Bag?.Items.Count ?? 0;

    public int Limit => Bag?.Limit ?? 0;

    public double TotalWeightKg => Bag?.TotalWeightKg ?? 0;

    public int DuplicatesRejected => Bag?.DuplicatesRejected ?? 0;

    public int UnknownRejected => Bag?.UnknownRejected ?? 0;

    /// <summary>Complex object between ViewModels.</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.Bag, out var value) && value is DispatchBag bag)
            Bag = bag;
    }

    /// <summary>Back to the dispatch bag page, which already shows a new empty bag.</summary>
    [RelayCommand]
    private Task DoneAsync() => _navigation.GoBackAsync();
}

/// <summary>One line of the bag summary's breakdown by destination city.</summary>
public sealed record CityCount(string City, int Count);
