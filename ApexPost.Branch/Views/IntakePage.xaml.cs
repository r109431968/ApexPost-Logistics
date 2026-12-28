using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in IntakeViewModel.</summary>
public partial class IntakePage : ContentPage
{
    public IntakePage(IntakeViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
