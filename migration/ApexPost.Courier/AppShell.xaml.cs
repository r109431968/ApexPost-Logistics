using ApexPost.Courier.Views;

namespace ApexPost.Courier;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        // Pushed on top of the list. The legacy app did Navigation.PushAsync(new DeliveryDetailsPage(delivery)).
        Routing.RegisterRoute(Routes.DeliveryDetails, typeof(DeliveryDetailsPage));
    }
}
