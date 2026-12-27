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
        BarcodeBox.SizeChanged += OnBarcodeSizeChanged;
    }

    // SizeChanged comes before the barcode view inside the box is arranged, so the value is given a moment later, when the
    // barcode view knows its size (see LabelViewModel.BarcodeValue).
    private void OnBarcodeSizeChanged(object? sender, EventArgs e)
    {
        if (BarcodeBox.Width <= 0 || BarcodeBox.Height <= 0)
            return;
        BarcodeBox.SizeChanged -= OnBarcodeSizeChanged;
        Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), _viewModel.OnBarcodeSized);
    }
}
