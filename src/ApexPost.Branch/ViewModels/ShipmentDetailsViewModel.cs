using System.Collections.ObjectModel;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Which part of the details page is showing (content switching: Overview / Scan history).</summary>
public enum DetailsSection
{
    Overview,
    ScanHistory,
}

/// <summary>One shipment and its scan history, with Edit and Delete.</summary>
public sealed class ShipmentDetailsViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly ShipmentChangeNotifier _changes;
    private Shipment _shipment;
    private DetailsSection _section = DetailsSection.Overview;
    private bool _notFound;

    public ShipmentDetailsViewModel(IShipmentDataService data, Shipment shipment, ShipmentChangeNotifier changes)
    {
        _data = data;
        _shipment = shipment;
        _changes = changes;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        ShowOverviewCommand = new RelayCommand(() => Section = DetailsSection.Overview);
        ShowScanHistoryCommand = new RelayCommand(() => Section = DetailsSection.ScanHistory);
        EditCommand = new AsyncRelayCommand(() => Navigator.OpenEditAsync(Shipment), () => !_notFound && !IsBusy);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => !_notFound && !IsBusy);
        BackCommand = new AsyncRelayCommand(Navigator.PopAsync);
    }

    /// <summary>Starts as the row from the list, then is replaced by the full record from the API.</summary>
    public Shipment Shipment
    {
        get => _shipment;
        private set
        {
            if (SetProperty(ref _shipment, value))
            {
                OnPropertyChanged(nameof(Title));
            }
        }
    }

    public ObservableCollection<ScanEvent> Scans { get; } = [];

    public string Title => Shipment.TrackingNumber;

    public DetailsSection Section
    {
        get => _section;
        private set
        {
            if (SetProperty(ref _section, value))
            {
                OnPropertyChanged(nameof(IsOverview));
                OnPropertyChanged(nameof(IsScanHistory));
            }
        }
    }

    public bool IsOverview => Section == DetailsSection.Overview;

    public bool IsScanHistory => Section == DetailsSection.ScanHistory;

    public bool HasNoScans => Scans.Count == 0;

    public AsyncRelayCommand LoadCommand { get; }

    public RelayCommand ShowOverviewCommand { get; }

    public RelayCommand ShowScanHistoryCommand { get; }

    public AsyncRelayCommand EditCommand { get; }

    public AsyncRelayCommand DeleteCommand { get; }

    public AsyncRelayCommand BackCommand { get; }

    protected override void OnBusyChanged()
    {
        EditCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
    }

    protected override void HandleProblem(ApiProblemException problem)
    {
        base.HandleProblem(problem);
        if (problem.Kind == ApiErrorKind.NotFound)
        {
            _notFound = true;
            EditCommand.RaiseCanExecuteChanged();
            DeleteCommand.RaiseCanExecuteChanged();
        }
    }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var full = await _data.GetShipmentAsync(Shipment.TrackingNumber);
        var scans = await _data.GetScansAsync(Shipment.TrackingNumber);

        Shipment = full;
        Scans.Clear();
        foreach (var scan in scans)
        {
            Scans.Add(scan);
        }

        OnPropertyChanged(nameof(HasNoScans));
    });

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
            await Navigator.PopToRootAsync();
        });
    }
}
