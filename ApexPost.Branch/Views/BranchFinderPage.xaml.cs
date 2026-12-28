using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in BranchFinderViewModel.</summary>
public partial class BranchFinderPage : ContentPage
{
    public BranchFinderPage(BranchFinderViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
