using ApexPost.Branch.Controls;
using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentDetailsPage : ContentPage
{
    private readonly ShipmentOverviewView _overview = new();
    private readonly ScanHistoryView _scanHistory = new();

    public ShipmentDetailsPage(ShipmentDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
        ContentHost.Content = _overview;
    }

    // Purely visual (Stage 2 content switching): the header decides which view the content host shows.
    private void OnSectionSelected(object? sender, DetailsSection section) =>
        ContentHost.Content = section == DetailsSection.Overview ? _overview : _scanHistory;
}
