using System.Windows.Input;
using ZXing.Net.Maui;
using ZXing.Net.Maui.Controls;

namespace ApexPost.Branch.Controls;

/// <summary>
/// The camera preview that reads barcodes. It wraps the ZXing.Net.Maui camera view so the pages need no platform code:
/// on Android it shows the camera, on Windows (where the library has no camera support) it shows a short message.
/// Each barcode read is passed to <see cref="DetectedCommand"/> as its text.
/// </summary>
public partial class ScannerView : ContentView
{
    public static readonly BindableProperty IsActiveProperty = BindableProperty.Create(
        nameof(IsActive), typeof(bool), typeof(ScannerView), false,
        propertyChanged: (bindable, _, _) => ((ScannerView)bindable).Refresh());

    public static readonly BindableProperty IsTorchOnProperty = BindableProperty.Create(
        nameof(IsTorchOn), typeof(bool), typeof(ScannerView), false,
        propertyChanged: (bindable, _, _) => ((ScannerView)bindable).Refresh());

    public static readonly BindableProperty DetectedCommandProperty =
        BindableProperty.Create(nameof(DetectedCommand), typeof(ICommand), typeof(ScannerView), null);

    private CameraBarcodeReaderView? _camera;

    public ScannerView()
    {
        InitializeComponent();
        UnavailableLabel.IsVisible = DeviceInfo.Platform != DevicePlatform.Android;
    }

    /// <summary>True while the page is showing and the camera permission is granted.</summary>
    public bool IsActive
    {
        get => (bool)GetValue(IsActiveProperty);
        set => SetValue(IsActiveProperty, value);
    }

    public bool IsTorchOn
    {
        get => (bool)GetValue(IsTorchOnProperty);
        set => SetValue(IsTorchOnProperty, value);
    }

    public ICommand? DetectedCommand
    {
        get => (ICommand?)GetValue(DetectedCommandProperty);
        set => SetValue(DetectedCommandProperty, value);
    }

    // Purely visual: create or remove the camera view and pass the torch setting on.
    private void Refresh()
    {
        if (DeviceInfo.Platform != DevicePlatform.Android)
        {
            return;
        }

        if (!IsActive)
        {
            if (_camera is not null)
            {
                _camera.IsDetecting = false;
                _camera.IsTorchOn = false;
                _camera.BarcodesDetected -= OnBarcodesDetected;
                Host.Remove(_camera);
                _camera = null;
            }

            return;
        }

        if (_camera is null)
        {
            _camera = new CameraBarcodeReaderView
            {
                Options = new BarcodeReaderOptions
                {
                    Formats = BarcodeFormats.TwoDimensional | BarcodeFormats.OneDimensional,
                    AutoRotate = true,
                    Multiple = false,
                    TryHarder = true,
                },
                IsDetecting = true,
            };
            _camera.BarcodesDetected += OnBarcodesDetected;
            Host.Insert(0, _camera);
        }

        _camera.IsTorchOn = IsTorchOn;
    }

    private void OnBarcodesDetected(object? sender, BarcodeDetectionEventArgs e)
    {
        var text = e.Results?.FirstOrDefault()?.Value;
        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        MainThread.BeginInvokeOnMainThread(() =>
        {
            if (DetectedCommand?.CanExecute(text) == true)
            {
                DetectedCommand.Execute(text);
            }
        });
    }
}
