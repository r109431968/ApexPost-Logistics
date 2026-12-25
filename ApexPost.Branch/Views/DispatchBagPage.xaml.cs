using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in DispatchBagViewModel.</summary>
public partial class DispatchBagPage : ContentPage
{
    public DispatchBagPage(DispatchBagViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
