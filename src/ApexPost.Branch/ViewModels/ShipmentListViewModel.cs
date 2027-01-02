using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Data;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>One status filter chip. IsNotSelected exists for the XAML, which shows one look or the other.</summary>
public sealed partial class FilterChip : ObservableObject
{
    private readonly Func<FilterChip, Task> _onSelect;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNotSelected))]
    private bool _isSelected;

    public FilterChip(string label, ShipmentStatus? status, Func<FilterChip, Task> onSelect)
    {
        Label = label;
        Status = status;
        _onSelect = onSelect;
    }

    public string Label { get; }

    public ShipmentStatus? Status { get; }

    public bool IsNotSelected => !IsSelected;

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task SelectAsync() => _onSelect(this);
}

/// <summary>The shipments list: search by city, status chips, paging, and opening a shipment.</summary>
public sealed partial class ShipmentListViewModel : ViewModelBase, IQueryAttributable
{
    private const int PageSize = AppConstants.PageSize;

    private readonly IShipmentDataService _data;
    private readonly IShipmentCache _cache;
    private readonly OutboxService _outbox;
    private ChangeSubscription? _outboxSubscription;
    private ShipmentStatus? _status;
    private bool _loadedOnce;

    [ObservableProperty]
    private string _lastUpdatedText = string.Empty;

    [ObservableProperty]
    private bool _showingSavedData;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WaitingText), nameof(HasWaiting))]
    private int _waitingCount;

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private Shipment? _selectedShipment;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    private int _totalCount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(CanGoPrevious), nameof(CanGoNext))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand), nameof(PreviousPageCommand))]
    private int _page = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText), nameof(CanGoNext))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    private int _totalPages = 1;

    public ShipmentListViewModel(IShipmentDataService data, ShipmentChangeNotifier changes, IShipmentCache cache, OutboxService outbox)
    {
        _data = data;
        _cache = cache;
        _outbox = outbox;
        changes.Changed += ReloadAsync;

        Filters =
        [
            new FilterChip("All", null, SelectChipAsync) { IsSelected = true },
            new FilterChip("Booked", ShipmentStatus.Created, SelectChipAsync),
            new FilterChip("Picked up", ShipmentStatus.PickedUp, SelectChipAsync),
            new FilterChip("In transit", ShipmentStatus.InTransit, SelectChipAsync),
            new FilterChip("Out for delivery", ShipmentStatus.OutForDelivery, SelectChipAsync),
            new FilterChip("Delivered", ShipmentStatus.Delivered, SelectChipAsync),
            new FilterChip("Failed", ShipmentStatus.Failed, SelectChipAsync),
        ];
    }

    public ObservableCollection<Shipment> Shipments { get; } = [];

    public ObservableCollection<FilterChip> Filters { get; }

    public string WaitingText => $"Waiting to send ({WaitingCount})";

    public bool HasWaiting => WaitingCount > 0;

    public string PageText => $"Page {Page} of {Math.Max(1, TotalPages)}";

    public string CountText => TotalCount == 1 ? "1 shipment" : $"{TotalCount} shipments";

    public bool CanGoPrevious => Page > 1;

    public bool CanGoNext => Page < TotalPages;

    /// <summary>The dashboard tiles open this page with //shipments?status=InTransit (or All, Failed ...).</summary>
    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        if (!query.TryGetValue(QueryKeys.Status, out var value) || value is not string text)
        {
            return;
        }

        ShipmentStatus? status = Enum.TryParse<ShipmentStatus>(text, ignoreCase: true, out var parsed) ? parsed : null;
        _ = ShowStatusAsync(status);
    }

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
        NextPageCommand.NotifyCanExecuteChanged();
        PreviousPageCommand.NotifyCanExecuteChanged();
    }

    private Task ReloadAsync() => LoadAsync(keepPage: true);

    // The page runs this every time it appears; the first time loads, later visits keep what is on screen.
    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task LoadIfNeededAsync() => _loadedOnce ? Task.CompletedTask : LoadAsync(keepPage: true);

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task RefreshAsync() => LoadAsync(keepPage: true);

    [RelayCommand(AllowConcurrentExecutions = false)]
    private Task SearchAsync() => LoadAsync(keepPage: false);

    // The page starts and stops listening to the outbox with its own visibility, so no listener outlives the page.
    [RelayCommand]
    private void Appear()
    {
        _outboxSubscription?.Dispose();
        _outboxSubscription = _outbox.Subscribe(() => MainThread.BeginInvokeOnMainThread(() => WaitingCount = _outbox.WaitingCount));
        WaitingCount = _outbox.WaitingCount;
    }

    [RelayCommand]
    private void Disappear()
    {
        _outboxSubscription?.Dispose();
        _outboxSubscription = null;
    }

    [RelayCommand]
    private Task OpenOutboxAsync() => Navigator.GoToAsync(Routes.Outbox);

    [RelayCommand]
    private async Task SendNowAsync()
    {
        if (await _outbox.SendNowAsync() is { } problem)
        {
            ErrorMessage = problem;
        }
        else
        {
            await LoadAsync(keepPage: true);
        }
    }

    private void ShowPage(ShipmentPage result)
    {
        Shipments.Clear();
        foreach (var shipment in result.Items)
        {
            Shipments.Add(shipment);
        }

        TotalCount = result.TotalCount;
        TotalPages = result.TotalPages;
        ShowingSavedData = result.IsFromCache;
        LastUpdatedText = result.LastUpdatedUtc is { } at ? $"Last updated {at.ToLocalTime():d MMM, HH:mm}" : "Not updated from the server yet";
    }

    private async Task LoadAsync(bool keepPage)
    {
        if (!keepPage)
        {
            Page = 1;
        }

        // The copy on the phone is shown first, so the list is there at once (also without a connection); the server refreshes it after.
        if (!_loadedOnce && _cache.GetCachedPage(new ShipmentQuery { Page = Page, PageSize = PageSize, Status = _status, City = SearchText }) is { } saved)
        {
            ShowPage(new ShipmentPage
            {
                Items = saved.Items,
                Page = saved.Page,
                PageSize = saved.PageSize,
                TotalCount = saved.TotalCount,
                TotalPages = saved.TotalPages,
                IsFromCache = true,
                LastUpdatedUtc = _cache.LastUpdatedUtc,
            });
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

            ShowPage(result);
            _loadedOnce = true;
        });
    }

    private Task SelectChipAsync(FilterChip chip) => ShowStatusAsync(chip.Status);

    private bool CanGoNextPage() => CanGoNext && !IsBusy;

    private bool CanGoPreviousPage() => CanGoPrevious && !IsBusy;

    [RelayCommand(CanExecute = nameof(CanGoNextPage), AllowConcurrentExecutions = false)]
    private Task NextPageAsync()
    {
        Page++;
        return LoadAsync(keepPage: true);
    }

    [RelayCommand(CanExecute = nameof(CanGoPreviousPage), AllowConcurrentExecutions = false)]
    private Task PreviousPageAsync()
    {
        Page--;
        return LoadAsync(keepPage: true);
    }

    [RelayCommand(AllowConcurrentExecutions = false)]
    private async Task OpenAsync(Shipment? shipment)
    {
        if (shipment is null)
        {
            return;
        }

        await Navigator.OpenDetailsAsync(shipment);

        // Clear the selection so the same row can be tapped again after coming back.
        SelectedShipment = null;
    }

    [RelayCommand]
    private Task NewShipmentAsync() => Navigator.GoToAsync(Routes.Absolute(Routes.NewShipment));
}
