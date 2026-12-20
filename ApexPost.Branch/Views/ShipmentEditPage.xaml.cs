using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

public partial class ShipmentEditPage : ContentPage
{
    public ShipmentEditPage(ShipmentEditViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
