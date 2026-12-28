using System.Collections.ObjectModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// UC6, nearest branch: reads Resources/Raw/branches.json, gets the current location (GPS, permission asked now) and sorts
/// the branches by Location.CalculateDistance; the distance is shown through DistanceConverter. A tap shows the branch's
/// details. Without a location (refused, off, or not available) the branches are listed by name and the reason is shown.
/// </summary>
public sealed partial class BranchFinderViewModel : ViewModelBase
{
    private readonly BranchDirectory _directory;
    private readonly LocationService _location;
    private readonly PermissionService _permissions;
    private bool _loaded;

    public BranchFinderViewModel(AppSession session, BranchDirectory directory, LocationService location, PermissionService permissions)
        : base(session)
    {
        _directory = directory;
        _location = location;
        _permissions = permissions;
        StatusText = "";
    }

    public ObservableCollection<BranchDistance> Branches { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyCanExecuteChangedFor(nameof(OpenInMapsCommand))]
    public partial BranchDistance? SelectedBranch { get; set; }

    public bool HasSelection => SelectedBranch is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation))]
    public partial Location? Here { get; private set; }

    public bool HasLocation => Here is not null;

    [ObservableProperty]
    public partial string StatusText { get; private set; }

    [ObservableProperty]
    public partial bool IsLocating { get; private set; }

    [ObservableProperty]
    public partial bool CanOpenSettings { get; private set; }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task AppearingAsync()
    {
        if (_loaded)
            return;
        _loaded = true;
        try
        {
            var branches = await _directory.GetAllAsync();
            Show(branches.OrderBy(branch => branch.Name).Select(branch => new BranchDistance(branch, double.NaN)));
        }
        catch (Exception exception) when (exception is IOException or System.Text.Json.JsonException)
        {
            ErrorLog.Write("Branches", exception);
            ShowError("The branch list could not be read.");
            return;
        }
        await LocateAsync();
    }

    /// <summary>Gets a fix and sorts the list by distance.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task LocateAsync()
    {
        IsLocating = true;
        StatusText = "Finding your location…";
        try
        {
            var result = await _location.GetFixAsync();
            CanOpenSettings = result.Problem is LocationProblem.PermissionDenied or LocationProblem.PermissionDeniedPermanently;
            if (result.Fix is not { } fix)
            {
                StatusText = LocationService.MessageFor(result.Problem, "Branches are listed by name instead.");
                return;
            }

            Here = fix.Position;
            Show(BranchDirectory.SortByDistance(await _directory.GetAllAsync(), fix.Position));
            StatusText = $"Sorted by distance from you · {fix.Details}";
        }
        finally
        {
            IsLocating = false;
        }
    }

    /// <summary>EventToCommandBehavior on the list's SelectionChanged: the details card shows the selected branch.</summary>
    [RelayCommand]
    private void BranchSelected()
    {
        // The two-way SelectedItem binding already set SelectedBranch; nothing else to load.
        OnPropertyChanged(nameof(HasSelection));
    }

    private bool CanOpenInMaps() => SelectedBranch is not null;

    [RelayCommand(CanExecute = nameof(CanOpenInMaps))]
    private async Task OpenInMapsAsync()
    {
        if (SelectedBranch is not { } selected)
            return;
        try
        {
            await Map.Default.OpenAsync(selected.Branch.Position, new MapLaunchOptions { Name = selected.Branch.Name });
        }
        catch (Exception exception)
        {
            ErrorLog.Write("Maps", exception);
            ShowError("No maps app could open this location.");
        }
    }

    [RelayCommand]
    private void OpenSettings() => _permissions.OpenSettings();

    private void Show(IEnumerable<BranchDistance> branches)
    {
        var selectedId = SelectedBranch?.Branch.Id;
        Branches.Clear();
        foreach (var branch in branches)
            Branches.Add(branch);
        SelectedBranch = selectedId is null ? null : Branches.FirstOrDefault(item => item.Branch.Id == selectedId);
    }
}
