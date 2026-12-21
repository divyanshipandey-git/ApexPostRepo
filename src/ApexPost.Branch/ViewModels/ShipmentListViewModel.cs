using System.Collections.ObjectModel;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>One status filter chip ("All", "In transit", ...).</summary>
public sealed class FilterChip : ObservableObject
{
    private bool _isSelected;

    public FilterChip(string label, ShipmentStatus? status)
    {
        Label = label;
        Status = status;
    }

    public string Label { get; }

    public ShipmentStatus? Status { get; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (SetProperty(ref _isSelected, value))
            {
                OnPropertyChanged(nameof(IsNotSelected));
            }
        }
    }

    public bool IsNotSelected => !_isSelected;
}

/// <summary>Shipments list: search by city, status chips, paging, and opening a shipment.</summary>
public sealed class ShipmentListViewModel : ViewModelBase
{
    private const int PageSize = AppConstants.PageSize;

    private readonly IShipmentDataService _data;
    private string _searchText = string.Empty;
    private int _page = 1;
    private int _totalPages = 1;
    private int _totalCount;
    private ShipmentStatus? _status;
    private Shipment? _selectedShipment;
    private bool _loadedOnce;

    public ShipmentListViewModel(IShipmentDataService data, ShipmentChangeNotifier changes)
    {
        _data = data;
        changes.Changed += ReloadAsync;

        Filters =
        [
            new FilterChip("All", null) { IsSelected = true },
            new FilterChip("Booked", ShipmentStatus.Created),
            new FilterChip("Picked up", ShipmentStatus.PickedUp),
            new FilterChip("In transit", ShipmentStatus.InTransit),
            new FilterChip("Out for delivery", ShipmentStatus.OutForDelivery),
            new FilterChip("Delivered", ShipmentStatus.Delivered),
            new FilterChip("Failed", ShipmentStatus.Failed),
        ];

        LoadCommand = new AsyncRelayCommand(LoadIfNeededAsync);
        RefreshCommand = new AsyncRelayCommand(() => LoadAsync(keepPage: true));
        SearchCommand = new AsyncRelayCommand(() => LoadAsync(keepPage: false));
        SelectStatusCommand = new AsyncRelayCommand(SelectStatusAsync);
        NextPageCommand = new AsyncRelayCommand(NextPageAsync, () => CanGoNext && !IsBusy);
        PreviousPageCommand = new AsyncRelayCommand(PreviousPageAsync, () => CanGoPrevious && !IsBusy);
        OpenCommand = new AsyncRelayCommand(OpenAsync);
        NewShipmentCommand = new AsyncRelayCommand(() => Navigator.GoToAsync(Routes.Absolute(Routes.NewShipment)));
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<FilterChip> Filters { get; }

    /// <summary>The API filters by city (it has no free-text search), so the search box is a city filter.</summary>
    public string SearchText
    {
        get => _searchText;
        set => SetProperty(ref _searchText, value);
    }

    public Shipment? SelectedShipment
    {
        get => _selectedShipment;
        set => SetProperty(ref _selectedShipment, value);
    }

    public int TotalCount
    {
        get => _totalCount;
        private set
        {
            if (SetProperty(ref _totalCount, value))
            {
                OnPropertyChanged(nameof(CountText));
            }
        }
    }

    public int Page
    {
        get => _page;
        private set
        {
            if (SetProperty(ref _page, value))
            {
                OnPagingChanged();
            }
        }
    }

    public int TotalPages
    {
        get => _totalPages;
        private set
        {
            if (SetProperty(ref _totalPages, value))
            {
                OnPagingChanged();
            }
        }
    }

    public string PageText => $"Page {Page} of {Math.Max(1, TotalPages)}";

    public string CountText => TotalCount == 1 ? "1 shipment" : $"{TotalCount} shipments";

    public bool CanGoPrevious => Page > 1;

    public bool CanGoNext => Page < TotalPages;

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand RefreshCommand { get; }

    public AsyncRelayCommand SearchCommand { get; }

    public AsyncRelayCommand SelectStatusCommand { get; }

    public AsyncRelayCommand NextPageCommand { get; }

    public AsyncRelayCommand PreviousPageCommand { get; }

    public AsyncRelayCommand OpenCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    /// <summary>Used by the dashboard's quick actions: show the list filtered to one status.</summary>
    public Task ShowStatusAsync(ShipmentStatus? status)
    {
        foreach (var chip in Filters)
        {
            chip.IsSelected = chip.Status == status;
        }

        _status = status;
        SearchText = string.Empty;
        return LoadAsync(keepPage: false);
    }

    protected override void OnBusyChanged()
    {
        NextPageCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
    }

    private Task ReloadAsync() => LoadAsync(keepPage: true);

    // The page runs this every time it appears; the first time loads, later visits keep what is on screen.
    private Task LoadIfNeededAsync() => _loadedOnce ? Task.CompletedTask : LoadAsync(keepPage: true);

    private async Task LoadAsync(bool keepPage)
    {
        if (!keepPage)
        {
            Page = 1;
        }

        await RunAsync(async () =>
        {
            var result = await _data.GetShipmentsAsync(new ShipmentQuery
            {
                Page = Page,
                PageSize = PageSize,
                Status = _status,
                City = SearchText,
            });

            // A delete can leave the current page past the end: go back to the last page that exists.
            if (result.Items.Count == 0 && result.TotalPages > 0 && Page > result.TotalPages)
            {
                Page = result.TotalPages;
                result = await _data.GetShipmentsAsync(new ShipmentQuery { Page = Page, PageSize = PageSize, Status = _status, City = SearchText });
            }

            Shipments.Clear();
            foreach (var shipment in result.Items)
            {
                Shipments.Add(shipment);
            }

            TotalCount = result.TotalCount;
            TotalPages = result.TotalPages;
            _loadedOnce = true;
        });
    }

    private Task SelectStatusAsync(object? parameter)
    {
        if (parameter is not FilterChip chip)
        {
            return Task.CompletedTask;
        }

        return ShowStatusAsync(chip.Status);
    }

    private Task NextPageAsync()
    {
        Page++;
        return LoadAsync(keepPage: true);
    }

    private Task PreviousPageAsync()
    {
        Page--;
        return LoadAsync(keepPage: true);
    }

    private async Task OpenAsync(object? parameter)
    {
        if (parameter is not Shipment shipment)
        {
            return;
        }

        await Navigator.OpenDetailsAsync(shipment);

        // Clear the selection so the same row can be tapped again after coming back.
        SelectedShipment = null;
    }

    private void OnPagingChanged()
    {
        OnPropertyChanged(nameof(PageText));
        OnPropertyChanged(nameof(CanGoPrevious));
        OnPropertyChanged(nameof(CanGoNext));
        NextPageCommand.RaiseCanExecuteChanged();
        PreviousPageCommand.RaiseCanExecuteChanged();
    }
}
