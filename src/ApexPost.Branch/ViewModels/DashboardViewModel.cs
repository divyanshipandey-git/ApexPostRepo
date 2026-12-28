using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>The dashboard: today's totals from the API and the quick actions.</summary>
public sealed partial class DashboardViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly SessionState _session;

    [ObservableProperty]
    private int _createdToday;

    [ObservableProperty]
    private int _inTransit;

    [ObservableProperty]
    private int _delivered;

    [ObservableProperty]
    private int _failed;

    [ObservableProperty]
    private bool _hasLoaded;

    public DashboardViewModel(IShipmentDataService data, SessionState session, ShipmentChangeNotifier changes)
    {
        _data = data;
        _session = session;
        changes.Changed += LoadAsync;
    }

    public DateTime Today => DateTime.Now;

    public string Greeting => string.IsNullOrEmpty(_session.UserName) ? "Welcome" : $"Welcome, {_session.UserName}";

    [RelayCommand(AllowConcurrentExecutions = false)]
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

    [RelayCommand]
    private Task ShowAllAsync() => ShowAsync(null);

    [RelayCommand]
    private Task ShowInTransitAsync() => ShowAsync(ShipmentStatus.InTransit);

    [RelayCommand]
    private Task ShowFailedAsync() => ShowAsync(ShipmentStatus.Failed);

    [RelayCommand]
    private Task NewShipmentAsync() => Navigator.GoToAsync(Routes.Absolute(Routes.NewShipment));

    [RelayCommand]
    private Task OpenDispatchBagAsync() => Navigator.GoToAsync(Routes.DispatchBag);

    [RelayCommand]
    private Task OpenCsvImportAsync() => Navigator.GoToAsync(Routes.CsvImport);

    [RelayCommand]
    private Task OpenBranchFinderAsync() => Navigator.GoToAsync(Routes.BranchFinder);

    [RelayCommand]
    private Task OpenDayReportAsync() => Navigator.GoToAsync(Routes.DayReport);

    // The status travels as a query parameter: //shipments?status=InTransit. The list ViewModel reads it (IQueryAttributable).
    private static Task ShowAsync(ShipmentStatus? status) =>
        Navigator.GoToAsync($"{Routes.Absolute(Routes.Shipments)}?{QueryKeys.Status}={status?.ToString() ?? "All"}");
}
