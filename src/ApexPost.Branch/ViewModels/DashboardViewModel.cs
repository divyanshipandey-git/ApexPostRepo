using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Dashboard: today's totals and quick actions.</summary>
public sealed class DashboardViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly SessionState _session;
    private readonly ShipmentListViewModel _list;
    private int _createdToday;
    private int _inTransit;
    private int _delivered;
    private int _failed;
    private bool _hasLoaded;

    public DashboardViewModel(IShipmentDataService data, SessionState session, ShipmentListViewModel list, ShipmentChangeNotifier changes)
    {
        _data = data;
        _session = session;
        _list = list;
        changes.Changed += LoadAsync;

        LoadCommand = new AsyncRelayCommand(LoadAsync);
        ShowAllCommand = new AsyncRelayCommand(() => ShowAsync(null));
        ShowInTransitCommand = new AsyncRelayCommand(() => ShowAsync(ShipmentStatus.InTransit));
        ShowFailedCommand = new AsyncRelayCommand(() => ShowAsync(ShipmentStatus.Failed));
        NewShipmentCommand = new AsyncRelayCommand(() => Navigator.GoToAsync(Routes.Absolute(Routes.NewShipment)));
    }

    public string Greeting => string.IsNullOrEmpty(_session.UserName) ? "Welcome" : $"Welcome, {_session.UserName}";

    public int CreatedToday
    {
        get => _createdToday;
        private set => SetProperty(ref _createdToday, value);
    }

    public int InTransit
    {
        get => _inTransit;
        private set => SetProperty(ref _inTransit, value);
    }

    public int Delivered
    {
        get => _delivered;
        private set => SetProperty(ref _delivered, value);
    }

    public int Failed
    {
        get => _failed;
        private set => SetProperty(ref _failed, value);
    }

    public bool HasLoaded
    {
        get => _hasLoaded;
        private set => SetProperty(ref _hasLoaded, value);
    }

    public AsyncRelayCommand LoadCommand { get; }

    public AsyncRelayCommand ShowAllCommand { get; }

    public AsyncRelayCommand ShowInTransitCommand { get; }

    public AsyncRelayCommand ShowFailedCommand { get; }

    public AsyncRelayCommand NewShipmentCommand { get; }

    private Task LoadAsync() => RunAsync(async () =>
    {
        var summary = await _data.GetDashboardAsync();
        CreatedToday = summary.CreatedToday;
        InTransit = summary.InTransit;
        Delivered = summary.Delivered;
        Failed = summary.Failed;
        HasLoaded = true;
        OnPropertyChanged(nameof(Greeting));
    });

    private async Task ShowAsync(ShipmentStatus? status)
    {
        await Navigator.GoToAsync(Routes.Absolute(Routes.Shipments));
        await _list.ShowStatusAsync(status);
    }
}
