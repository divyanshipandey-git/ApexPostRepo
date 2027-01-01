using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

public enum DetailsSection
{
    Overview,
    ScanHistory,
}

/// <summary>
/// One shipment and its scan history. The page is opened by route with only the tracking number
/// (shipment-details?trackingNumber=APX-12345678); the shipment itself is always loaded from the API.
/// </summary>
public sealed partial class ShipmentDetailsViewModel : ViewModelBase, IQueryAttributable
{
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private readonly IntakeStore _intakeStore;
    private readonly IShipmentCache _cache;
    private bool _notFound;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private Shipment _shipment = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOverview), nameof(IsScanHistory))]
    private DetailsSection _section = DetailsSection.Overview;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIntake), nameof(HasIntakeNotes), nameof(IntakePoint), nameof(IntakePhotoPath))]
    private IntakeRecord? _intake;

    public ShipmentDetailsViewModel(IShipmentDataService data, ShipmentChangeNotifier changes, IntakeStore intakeStore, IShipmentCache cache)
    {
        _data = data;
        _cache = cache;
        _changes = changes;
        _intakeStore = intakeStore;
    }

    public bool HasIntake => Intake is not null;

    public bool HasIntakeNotes => !string.IsNullOrWhiteSpace(Intake?.Notes);

    public GeoPoint IntakePoint => new(Intake?.Latitude ?? 0, Intake?.Longitude ?? 0);

    public string? IntakePhotoPath => Intake?.PhotoFile is { } file ? _intakeStore.PhotoPath(file) : null;

    public ObservableCollection<ScanEvent> Scans { get; } = [];

    public string Title => Shipment.TrackingNumber;

    public bool IsOverview => Section == DetailsSection.Overview;

    public bool IsScanHistory => Section == DetailsSection.ScanHistory;

    public bool HasNoScans => Scans.Count == 0;

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (query.TryGetValue(QueryKeys.TrackingNumber, out var value) && value is string trackingNumber && !string.IsNullOrWhiteSpace(trackingNumber))
        {
            Shipment = new Shipment { TrackingNumber = trackingNumber };
        }
    }

    protected override void OnBusyChanged()
    {
        EditCommand.NotifyCanExecuteChanged();
        DeleteCommand.NotifyCanExecuteChanged();
    }

    protected override void HandleProblem(ApiProblemException problem)
    {
        base.HandleProblem(problem);
        if (problem.Kind == ApiErrorKind.NotFound)
        {
            _notFound = true;
            EditCommand.NotifyCanExecuteChanged();
            DeleteCommand.NotifyCanExecuteChanged();
        }
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadAsync()
    {
        // The copy on the phone is shown first; the server's answer replaces it.
        if (string.IsNullOrEmpty(Shipment.RecipientName) && _cache.GetCachedShipment(Shipment.TrackingNumber) is { } saved)
        {
            Shipment = saved;
        }

        return LoadFromServerAsync();
    }

    private Task LoadFromServerAsync() => RunAsync(async () =>
    {
        var full = await _data.GetShipmentAsync(Shipment.TrackingNumber);
        var scans = await _data.GetScansAsync(Shipment.TrackingNumber);

        Shipment = full;
        Intake = await _intakeStore.GetAsync(full.TrackingNumber);
        Scans.Clear();
        foreach (var scan in scans)
        {
            Scans.Add(scan);
        }

        OnPropertyChanged(nameof(HasNoScans));
    });

    [RelayCommand]
    private void ShowOverview() => Section = DetailsSection.Overview;

    [RelayCommand]
    private void ShowScanHistory() => Section = DetailsSection.ScanHistory;

    private bool CanChange() => !_notFound && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanChange))]
    private Task EditAsync() =>
        Navigator.GoToAsync($"{Routes.ShipmentEdit}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(Shipment.TrackingNumber)}");

    [RelayCommand(CanExecute = nameof(CanChange), AllowConcurrentExecutions = false)]
    private async Task DeleteAsync()
    {
        var confirmed = await Navigator.ConfirmAsync(
            "Delete shipment",
            $"Delete {Shipment.TrackingNumber}? This cannot be undone.",
            "Delete",
            "Cancel");
        if (!confirmed)
        {
            return;
        }

        await RunAsync(async () =>
        {
            await _data.DeleteShipmentAsync(Shipment.TrackingNumber);
            await _changes.RaiseChangedAsync();
            await Navigator.GoToAsync("..");
        });
    }

    [RelayCommand]
    private Task BackAsync() => Navigator.GoToAsync("..");

    [RelayCommand]
    private Task ReceiveAsync() =>
        Navigator.GoToAsync($"{Routes.Intake}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(Shipment.TrackingNumber)}");

    [RelayCommand]
    private Task ShowLabelAsync() =>
        Navigator.GoToAsync($"{Routes.Label}?{QueryKeys.TrackingNumber}={Uri.EscapeDataString(Shipment.TrackingNumber)}");
}
