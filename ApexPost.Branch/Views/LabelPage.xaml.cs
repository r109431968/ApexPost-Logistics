using ApexPost.Branch.ViewModels;

namespace ApexPost.Branch.Views;

/// <summary>Resolved from the DI container by its Shell route; all logic is in LabelViewModel.</summary>
public partial class LabelPage : ContentPage
{
    private readonly LabelViewModel _viewModel;

    public LabelPage(LabelViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        Code128View.SizeChanged += OnBarcodeSizeChanged;
    }

    // SizeChanged comes before the handler is arranged, so the value is given one dispatcher turn later, when the barcode
    // view knows its size (see LabelViewModel.BarcodeValue).
    private void OnBarcodeSizeChanged(object? sender, EventArgs e)
    {
        if (Code128View.Width <= 0 || Code128View.Height <= 0)
            return;
        Code128View.SizeChanged -= OnBarcodeSizeChanged;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), _viewModel.OnBarcodeSized);
    }
}
