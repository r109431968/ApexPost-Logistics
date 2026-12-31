using ApexPost.Courier.ViewModels;

namespace ApexPost.Courier.Views;

/// <summary>
/// The view model comes through the constructor (was <c>new DeliveriesViewModel()</c>). Shell creates the page through DI.
/// The iOS-only padding of the legacy page is gone: MAUI handles the safe area, and the app targets Android
/// and Windows.
/// </summary>
public partial class DeliveriesPage : ContentPage
{
    private readonly DeliveriesViewModel _viewModel;

    public DeliveriesPage(DeliveriesViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();

        _viewModel.StartClock(Dispatcher);
        _viewModel.StartWatchingConnection();

        if (_viewModel.Deliveries.Count == 0)
            _viewModel.LoadCommand.Execute(null);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();

        _viewModel.StopClock();
        _viewModel.StopWatchingConnection();
    }

    // The handler goes away when the page is removed for good (not when the details page is pushed on top), so this is where the
    // view model stops receiving messages.
    protected override void OnHandlerChanged()
    {
        base.OnHandlerChanged();
        if (Handler is null)
            _viewModel.Deactivate();
    }
}
