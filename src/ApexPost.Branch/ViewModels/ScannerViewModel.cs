using System.Diagnostics;
using System.Text.RegularExpressions;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Messages;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Device;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// One scanner page for three jobs, chosen by the route: scanner?purpose=find (open the shipment, or offer to create it),
/// scanner?purpose=intake (give the scanned number back to the intake page) and scanner?purpose=bag (add it to the
/// dispatch bag and keep scanning). Manual entry always works, and is the only way in on Windows.
/// </summary>
public sealed partial class ScannerViewModel : ViewModelBase, IQueryAttributable
{
    private static readonly Regex TrackingPattern = new(@"^APX-\d{8}$", RegexOptions.Compiled);
    private readonly IShipmentDataService _data;
    private readonly Stopwatch _clock = new();
    private string _lastValue = string.Empty;
    private DateTime _lastAtUtc = DateTime.MinValue;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(IsBagMode), nameof(Hint))]
    private ScanPurpose _purpose = ScanPurpose.Find;

    [ObservableProperty]
    private bool _cameraActive;

    [ObservableProperty]
    private bool _isTorchOn;

    [ObservableProperty]
    private string _statusText = "Point the camera at a shipment label.";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ManualIsValid))]
    [NotifyCanExecuteChangedFor(nameof(UseManualEntryCommand))]
    private string _manualEntry = string.Empty;

    [ObservableProperty]
    private Color _flashColor = Colors.Transparent;

    [ObservableProperty]
    private double _flashOpacity;

    [ObservableProperty]
    private int _bagCount;

    [ObservableProperty]
    private int _bagLimit = AppSettings.BagLimit;

    public ScannerViewModel(IShipmentDataService data)
    {
        _data = data;
    }

    public bool IsCameraSupported => PermissionService.IsAndroid;

    public bool ManualIsValid => TrackingPattern.IsMatch(ManualEntry.Trim().ToUpperInvariant());

    public bool IsBagMode => Purpose == ScanPurpose.Bag;

    public string Title => Purpose switch
    {
        ScanPurpose.Intake => "Scan to check the parcel",
        ScanPurpose.Bag => "Scan into the bag",
        _ => "Scan a shipment",
    };

    public string Hint => Purpose switch
    {
        ScanPurpose.Intake => "Scan the label to confirm it is the parcel you are receiving.",
        ScanPurpose.Bag => "Scan each parcel. Duplicates and unknown numbers are rejected.",
        _ => "Scan a label to open the shipment. If it is new you can create it.",
    };

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.Purpose, out var value) && value is string text
            && Enum.TryParse<ScanPurpose>(text, ignoreCase: true, out var purpose))
        {
            Purpose = purpose;
        }
    }

    /// <summary>Called by the page when it appears and by Try again: asks for the camera permission, then starts the preview.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task StartAsync()
    {
        BagLimit = AppSettings.BagLimit;
        _lastValue = string.Empty;
        if (!IsCameraSupported)
        {
            StatusText = "Camera scanning is not available on Windows. Type the tracking number below.";
            return;
        }

        var permission = await PermissionService.EnsureCameraAsync();
        if (permission == PermissionOutcome.Granted)
        {
            CameraActive = true;
            StatusText = "Point the camera at a shipment label.";
            _clock.Restart();
        }
        else
        {
            CameraActive = false;
            StatusText = "The camera is switched off because its permission was not given. Use the number below, or try again.";
        }
    }

    /// <summary>Called when the page disappears: stop the camera and the torch so the phone is not left recording.</summary>
    [RelayCommand]
    private void Stop()
    {
        CameraActive = false;
        IsTorchOn = false;
    }

    [RelayCommand]
    private void ToggleTorch() => IsTorchOn = !IsTorchOn;

    private bool CanUseManualEntry() => ManualIsValid && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanUseManualEntry), AllowConcurrentExecutions = false)]
    private async Task UseManualEntryAsync()
    {
        var value = ManualEntry.Trim().ToUpperInvariant();
        ManualEntry = string.Empty;
        await HandleAsync(value, manual: true);
    }

    protected override void OnBusyChanged() => UseManualEntryCommand.NotifyCanExecuteChanged();

    /// <summary>One barcode was read by the camera.</summary>
    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task DetectedAsync(string? raw)
    {
        var value = (raw ?? string.Empty).Trim().ToUpperInvariant();
        if (value.Length == 0)
        {
            return;
        }

        // The camera reports the same label many times a second; ignore a repeat of the last value for a moment.
        // In bag mode a label that stays in view is ignored until another one is read, so it is rejected only once.
        var isRepeat = value == _lastValue
            && (Purpose == ScanPurpose.Bag || DateTime.UtcNow - _lastAtUtc < TimeSpan.FromMilliseconds(1500));
        if (isRepeat)
        {
            return;
        }

        _lastValue = value;
        _lastAtUtc = DateTime.UtcNow;
        var seconds = _clock.Elapsed.TotalSeconds;
        await HandleAsync(value, manual: false, decodeSeconds: seconds);
        _clock.Restart();
    }

    private async Task HandleAsync(string value, bool manual, double? decodeSeconds = null)
    {
        if (!TrackingPattern.IsMatch(value))
        {
            await RejectAsync($"{value} is not an ApexPost tracking number.");
            return;
        }

        StatusText = decodeSeconds is double s ? $"Read {value} in {s:F1} s" : $"Using {value}";

        switch (Purpose)
        {
            case ScanPurpose.Intake:
                ScanFeedback.Accepted();
                await FlashAsync("StatusDelivered");
                await Navigator.GoToAsync("..", new ShellNavigationQueryParameters { { QueryKeys.Scanned, value } });
                break;

            case ScanPurpose.Bag:
                await AddToBagAsync(value);
                break;

            default:
                await FindAsync(value);
                break;
        }
    }

    private async Task FindAsync(string value)
    {
        await RunAsync(async () =>
        {
            try
            {
                await _data.GetShipmentAsync(value);
            }
            catch (Exception ex) when (ApiErrorMapper.From(ex).Kind == ApiErrorKind.NotFound)
            {
                ScanFeedback.Rejected();
                await FlashAsync("StatusFailed");
                var create = await Navigator.ConfirmAsync(
                    "Shipment not found",
                    $"{value} is not in the system. Create it now?",
                    "Create shipment",
                    "Scan again");
                if (create)
                {
                    await Navigator.GoToAsync($"../{Routes.ShipmentEdit}?{QueryKeys.Mode}=create&{QueryKeys.TrackingNumber}={Uri.EscapeDataString(value)}");
                }

                return;
            }

            ScanFeedback.Accepted();
            await FlashAsync("StatusDelivered");
            await Navigator.GoToAsync($"../{Routes.ShipmentDetails}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(value)}");
        });
    }

    private async Task AddToBagAsync(string value)
    {
        try
        {
            var result = await WeakReferenceMessenger.Default.Send(new BagScanRequest(value));
            BagCount = result.Count;
            BagLimit = result.Limit;
            StatusText = $"{result.Entry.TrackingNumber}: {result.Entry.Reason}";
            if (result.Entry.IsAccepted)
            {
                ScanFeedback.Accepted();
                await FlashAsync("StatusDelivered");
            }
            else
            {
                ScanFeedback.Rejected();
                await FlashAsync("StatusFailed");
            }
        }
        catch (InvalidOperationException)
        {
            // Nobody answered: the bag page is gone. Leave the scanner instead of scanning into nothing.
            await Navigator.GoToAsync("..");
        }
    }

    private async Task RejectAsync(string message)
    {
        StatusText = message;
        ScanFeedback.Rejected();
        await FlashAsync("StatusFailed");
    }

    // A short colour flash over the preview: green for a good scan, red for a rejected one.
    private async Task FlashAsync(string colorKey)
    {
        if (Application.Current?.Resources.TryGetValue(colorKey, out var color) == true && color is Color c)
        {
            FlashColor = c;
        }

        FlashOpacity = 0.45;
        await Task.Delay(350);
        FlashOpacity = 0;
    }

    [RelayCommand]
    private Task DoneAsync() => Navigator.GoToAsync("..");
}
