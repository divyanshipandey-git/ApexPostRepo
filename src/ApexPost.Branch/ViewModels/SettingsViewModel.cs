using ApexPost.Branch.Helpers;
using ApexPost.Branch.Services;

namespace ApexPost.Branch.ViewModels;

/// <summary>Settings: theme switch, the API address in use, and sign out.</summary>
public sealed class SettingsViewModel : ViewModelBase
{
    private readonly IShipmentDataService _data;
    private readonly SessionState _session;
    private bool _isDarkTheme;

    public SettingsViewModel(IShipmentDataService data, SessionState session)
    {
        _data = data;
        _session = session;
        _isDarkTheme = ThemeManager.IsDark;
        SignOutCommand = new RelayCommand(SignOut);
    }

    /// <summary>Two-way bound to the Switch: changing it switches the theme at runtime.</summary>
    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                ThemeManager.Apply(value);
            }
        }
    }

    public string ApiAddress => Services.ApiAddress.Display;

    public string SignedInAs => string.IsNullOrEmpty(_session.UserName) ? "Not signed in" : $"{_session.UserName} ({_session.Role})";

    public string DataSource => _data is InMemoryShipmentDataService ? "Sample data (in memory)" : "Live ApexPost API";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    public RelayCommand SignOutCommand { get; }

    private void SignOut()
    {
        _data.SignOut();
        Navigator.ShowSignIn();
    }
}
