using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in BagSummaryViewModel.</summary>
public partial class BagSummaryPage : ContentPage
{
    public BagSummaryPage(BagSummaryViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
