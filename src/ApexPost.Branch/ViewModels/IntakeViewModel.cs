using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Device;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Counter intake for one parcel: a photo, its condition, notes and where it was received. The record and the photo are
/// saved on the device only (the API has no endpoint for them). Opened with intake?trackingNumber=APX-12345678.
/// </summary>
public sealed partial class IntakeViewModel : ViewModelBase, IQueryAttributable
{
    public const int NotesLimit = 300;

    private readonly IntakeStore _store;
    private string? _storedPhotoFile;
    private long _storedPhotoBytes;
    private CancellationTokenSource? _gpsCancel;

    [ObservableProperty]
    private string _trackingNumber = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPhoto), nameof(NoPhoto))]
    private string? _photoPath;

    [ObservableProperty]
    private ParcelCondition _condition = ParcelCondition.Good;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NotesCounter))]
    private string _notes = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation), nameof(LocationPoint))]
    private double? _latitude;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLocation), nameof(LocationPoint))]
    private double? _longitude;

    [ObservableProperty]
    private double? _accuracyMeters;

    [ObservableProperty]
    private DateTimeOffset? _locationAt;

    [ObservableProperty]
    private double? _fixSeconds;

    [ObservableProperty]
    private string _locationStatus = "Location not recorded yet.";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(MarkLocationCommand), nameof(SaveCommand))]
    private bool _isLocating;

    [ObservableProperty]
    private string _scanCheck = string.Empty;

    [ObservableProperty]
    private string _photoInfo = string.Empty;

    public IntakeViewModel(IntakeStore store)
    {
        _store = store;
    }

    public IReadOnlyList<ParcelCondition> Conditions { get; } = Enum.GetValues<ParcelCondition>();

    public bool HasPhoto => !string.IsNullOrEmpty(PhotoPath);

    public bool NoPhoto => !HasPhoto;

    public bool HasLocation => Latitude.HasValue && Longitude.HasValue;

    public GeoPoint LocationPoint => new(Latitude ?? 0, Longitude ?? 0);

    public string NotesCounter => $"{Notes.Length} / {NotesLimit}";

    public bool IsCaptureSupported => MediaPicker.Default.IsCaptureSupported;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var number) && number is string text && TrackingNumber.Length == 0)
        {
            TrackingNumber = text;
        }

        // The scanner page hands the scanned value back when it closes.
        if (query.TryGetValue(QueryKeys.Scanned, out var scanned) && scanned is string value)
        {
            ScanCheck = string.Equals(value, TrackingNumber, StringComparison.OrdinalIgnoreCase)
                ? $"Label scanned: {value} matches this shipment."
                : $"Warning: the label says {value} but this intake is for {TrackingNumber}.";
        }
    }

    [RelayCommand]
    private Task ScanLabelAsync() => Navigator.GoToAsync($"{Routes.Scanner}?{QueryKeys.Purpose}={nameof(ScanPurpose.Intake)}");

    /// <summary>Loads an earlier record for this shipment so the staff member can see and change it.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        if (_storedPhotoFile is not null || Notes.Length > 0 || HasLocation || TrackingNumber.Length == 0)
        {
            return;
        }

        var existing = await _store.GetAsync(TrackingNumber);
        if (existing is null)
        {
            return;
        }

        Condition = existing.Condition;
        Notes = existing.Notes;
        _storedPhotoFile = existing.PhotoFile;
        _storedPhotoBytes = existing.PhotoBytes;
        PhotoPath = existing.PhotoFile is null ? null : _store.PhotoPath(existing.PhotoFile);
        Latitude = existing.Latitude;
        Longitude = existing.Longitude;
        AccuracyMeters = existing.AccuracyMeters;
        LocationAt = existing.LocationAtUtc;
        FixSeconds = existing.FixSeconds;
        LocationStatus = existing.HasLocation ? "Location recorded earlier." : LocationStatus;
        PhotoInfo = existing.HasPhoto ? $"Saved photo, {existing.PhotoBytes / 1024} KB" : string.Empty;
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task TakePhotoAsync()
    {
        ErrorMessage = null;
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            await ChoosePhotoAsync();
            return;
        }

        var permission = await PermissionService.EnsureCameraAsync();
        if (permission != PermissionOutcome.Granted)
        {
            ErrorMessage = "No photo was taken because the camera permission was not given.";
            return;
        }

        try
        {
            var photo = await MediaPicker.Default.CapturePhotoAsync();
            await KeepAsync(photo);
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or PermissionException or InvalidOperationException)
        {
            ErrorMessage = "The camera could not be opened on this device.";
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task ChoosePhotoAsync()
    {
        ErrorMessage = null;
        try
        {
            var photo = await MediaPicker.Default.PickPhotoAsync();
            await KeepAsync(photo);
        }
        catch (Exception ex) when (ex is FeatureNotSupportedException or PermissionException or InvalidOperationException)
        {
            ErrorMessage = "A photo could not be picked on this device.";
        }
    }

    private async Task KeepAsync(FileResult? photo)
    {
        if (photo is null)
        {
            return;
        }

        var previous = _storedPhotoFile;
        var (file, bytes) = await _store.StorePhotoAsync(photo, TrackingNumber);
        _storedPhotoFile = file;
        _storedPhotoBytes = bytes;
        PhotoPath = _store.PhotoPath(file);
        PhotoInfo = $"Photo ready, {bytes / 1024} KB";
        if (previous is not null && previous != file && !await IsStillSavedAsync(previous))
        {
            _store.DeletePhotoFile(previous);
        }
    }

    // A photo that belongs to the record already on disk stays until the new record replaces it.
    private async Task<bool> IsStillSavedAsync(string photoFile)
    {
        var saved = await _store.GetAsync(TrackingNumber);
        return saved?.PhotoFile == photoFile;
    }

    [RelayCommand]
    private void RemovePhoto()
    {
        PhotoPath = null;
        _storedPhotoFile = null;
        _storedPhotoBytes = 0;
        PhotoInfo = string.Empty;
    }

    private bool CanMarkLocation() => !IsLocating;

    [RelayCommand(CanExecute = nameof(CanMarkLocation))]
    private async Task MarkLocationAsync()
    {
        IsLocating = true;
        LocationStatus = $"Looking for a position (up to {AppConstants.GpsTimeoutSeconds} s)...";
        _gpsCancel = new CancellationTokenSource();
        try
        {
            var (fix, problem) = await LocationService.GetFixAsync(_gpsCancel.Token);
            if (fix is null)
            {
                LocationStatus = problem ?? "No position found.";
                return;
            }

            Latitude = fix.Latitude;
            Longitude = fix.Longitude;
            AccuracyMeters = fix.AccuracyMeters;
            LocationAt = fix.Timestamp;
            FixSeconds = fix.Seconds;
            LocationStatus = "Location recorded.";
        }
        finally
        {
            _gpsCancel.Dispose();
            _gpsCancel = null;
            IsLocating = false;
        }
    }

    [RelayCommand]
    private void CancelLocation() => _gpsCancel?.Cancel();

    private bool CanSave() => !IsLocating && TrackingNumber.Length > 0;

    [RelayCommand(CanExecute = nameof(CanSave), AllowConcurrentExecutions = false)]
    private async Task SaveAsync()
    {
        if (Notes.Length > NotesLimit)
        {
            ErrorMessage = $"Notes can be at most {NotesLimit} characters.";
            return;
        }

        await _store.SaveAsync(new IntakeRecord
        {
            TrackingNumber = TrackingNumber,
            ReceivedAtUtc = DateTimeOffset.UtcNow,
            Condition = Condition,
            Notes = Notes.Trim(),
            PhotoFile = _storedPhotoFile,
            PhotoBytes = _storedPhotoBytes,
            Latitude = Latitude,
            Longitude = Longitude,
            AccuracyMeters = AccuracyMeters,
            LocationAtUtc = LocationAt,
            FixSeconds = FixSeconds,
        });
        await Navigator.GoToAsync("..");
    }

    [RelayCommand]
    private Task CancelAsync() => Navigator.GoToAsync("..");
}
