using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

/// <summary>Was <c>new DeliveryDetailsPage(delivery)</c> creating its own view model; now Shell creates both through DI.</summary>
public partial class DeliveryDetailsPage : ContentPage
{
    public DeliveryDetailsPage(DeliveryDetailsViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = viewModel;
    }
}
