using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>
/// Settings: theme (System, Light or Dark), the dispatch bag limit and GPS accuracy (all remembered between runs),
/// the API address in use, who is signed in, and Sign out.
/// </summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly SessionState _session;

    [ObservableProperty]
    private ThemeMode _themeMode;

    [ObservableProperty]
    private double _bagLimit;

    [ObservableProperty]
    private GpsAccuracyChoice _gpsAccuracy;

    public SettingsViewModel(IShipmentDataService data, SessionState session)
    {
        _data = data;
        _session = session;
        _themeMode = AppSettings.ThemeMode;
        _bagLimit = AppSettings.BagLimit;
        _gpsAccuracy = AppSettings.GpsAccuracy;
    }

    public IReadOnlyList<ThemeMode> ThemeModes { get; } = Enum.GetValues<ThemeMode>();

    public IReadOnlyList<GpsAccuracyChoice> GpsAccuracies { get; } = Enum.GetValues<GpsAccuracyChoice>();

    public string ApiAddress => Services.ApiAddress.Display;

    public string SignedInAs => string.IsNullOrEmpty(_session.UserName) ? "Not signed in" : $"{_session.UserName} ({_session.Role})";

    public string DataSource => _data is InMemoryShipmentDataService ? "Sample data (in memory)" : "Live ApexPost API";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    partial void OnThemeModeChanged(ThemeMode value) => ThemeManager.Apply(value);

    partial void OnBagLimitChanged(double value) => AppSettings.BagLimit = (int)Math.Round(value);

    partial void OnGpsAccuracyChanged(GpsAccuracyChoice value) => AppSettings.GpsAccuracy = value;

    [RelayCommand]
    private void IncreaseBagLimit() => BagLimit = Math.Min(AppConstants.MaxBagLimit, BagLimit + 1);

    [RelayCommand]
    private void DecreaseBagLimit() => BagLimit = Math.Max(1, BagLimit - 1);

    [RelayCommand]
    private void SignOut()
    {
        _data.SignOut();
        Navigator.ShowSignIn();
    }
}
