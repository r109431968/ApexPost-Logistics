using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in LabelViewModel.</summary>
public partial class LabelPage : ContentPage
{
    public LabelPage(LabelViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
