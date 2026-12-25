using System.ComponentModel;
using ApexPost.Branch.Services;
using ApexPost.Branch.ViewModels;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch.Views;

/// <summary>
/// The camera view is the one part of the scanner that is built in code: it must exist only when the ViewModel says the camera
/// may be used (Android, permission granted). Creating a CameraBarcodeReaderView on Windows, or before the permission, would
/// try to open the camera. The ViewModel never sees the view: it gets the decoded text through OnBarcodeDetected, and the view
/// follows IsDetecting and IsTorchOn through bindings.
/// </summary>
public partial class ScannerPage : ContentPage
{
    private readonly ScannerViewModel _viewModel;
    private CameraBarcodeReaderView? _camera;

    public ScannerPage(ScannerViewModel viewModel)
    {
        InitializeComponent();
        BindingContext = _viewModel = viewModel;
        viewModel.PropertyChanged += OnViewModelPropertyChanged;
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ScannerViewModel.IsCameraOn) && _viewModel.IsCameraOn && _camera is null)
            CreateCamera();
    }

    private void CreateCamera()
    {
        try
        {
            _camera = new CameraBarcodeReaderView
            {
                CameraLocation = CameraLocation.Rear,
                Options = new BarcodeReaderOptions
                {
                    // The ApexPost labels carry a QR code and a Code 128 barcode (UC4). Fewer formats = faster decoding.
                    Formats = BarcodeFormat.QrCode | BarcodeFormat.Code128,
                    AutoRotate = true,
                    Multiple = false,
                    TryHarder = false
                }
            };
            _camera.SetBinding(CameraBarcodeReaderView.IsDetectingProperty, static (ScannerViewModel vm) => vm.IsDetecting);
            _camera.SetBinding(CameraBarcodeReaderView.IsTorchOnProperty, static (ScannerViewModel vm) => vm.IsTorchOn);
            _camera.BarcodesDetected += OnBarcodesDetected;
            CameraHost.Content = _camera;
        }
        catch (Exception exception)
        {
            // A camera that cannot start must not stop the app: manual entry stays available.
            ErrorLog.Write("Scanner camera", exception);
            _camera = null;
        }
    }

    // Runs on a camera thread; the ViewModel moves the work to the main thread.
    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        if (e.Results?.FirstOrDefault() is { Value: { Length: > 0 } value } result)
            _viewModel.OnBarcodeDetected(value, result.Format.ToString());
    }

    protected override void OnNavigatedFrom(NavigatedFromEventArgs args)
    {
        base.OnNavigatedFrom(args);
        // Leaving for good (back or replaced): release the camera.
        if (Navigation.NavigationStack.Contains(this) || _camera is null)
            return;
        _camera.BarcodesDetected -= OnBarcodesDetected;
        CameraHost.Content = null;
        _camera.Handler?.DisconnectHandler();
        _camera = null;
    }
}
