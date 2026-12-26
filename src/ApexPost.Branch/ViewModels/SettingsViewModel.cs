using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Settings: the theme switch, the API address in use, who is signed in, and Sign out.</summary>
public sealed partial class SettingsViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly SessionState _session;

    [ObservableProperty]
    private bool _isDarkTheme;

    public SettingsViewModel(IShipmentDataService data, SessionState session)
    {
        _data = data;
        _session = session;
        _isDarkTheme = ThemeManager.IsDark;
    }

    public string ApiAddress => Services.ApiAddress.Display;

    public string SignedInAs => string.IsNullOrEmpty(_session.UserName) ? "Not signed in" : $"{_session.UserName} ({_session.Role})";

    public string DataSource => _data is InMemoryShipmentDataService ? "Sample data (in memory)" : "Live ApexPost API";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    partial void OnIsDarkThemeChanged(bool value) => ThemeManager.Apply(value);

    [RelayCommand]
    private void SignOut()
    {
        _data.SignOut();
        Navigator.ShowSignIn();
    }
}
