using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ApexPost.Branch.Helpers;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services;
using ApexPost.Branch.Services.Push;
using ApexPost.Branch.Services.Security;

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

    private readonly PushService _push;
    private readonly BranchDirectory _branches;
    private readonly TokenStorageService _tokens;
    private bool _settingAlerts;

    [ObservableProperty]
    private bool _alertsEnabled;

    [ObservableProperty]
    private bool _topicEnabled;

    [ObservableProperty]
    private string _tokenText = "No token yet";

    [ObservableProperty]
    private string _pushMessage = string.Empty;

    [ObservableProperty]
    private string _deviceIdText = string.Empty;

    [ObservableProperty]
    private BranchOffice? _selectedBranch;

    public SettingsViewModel(IShipmentDataService data, SessionState session, PushService push, BranchDirectory branches, TokenStorageService tokens)
    {
        _data = data;
        _session = session;
        _push = push;
        _branches = branches;
        _tokens = tokens;
        _alertsEnabled = push.AlertsOn;
        _topicEnabled = push.TopicOn;
        _push.TokenChanged += RefreshToken;
        _themeMode = AppSettings.ThemeMode;
        _bagLimit = AppSettings.BagLimit;
        _gpsAccuracy = AppSettings.GpsAccuracy;
    }

    public IReadOnlyList<ThemeMode> ThemeModes { get; } = Enum.GetValues<ThemeMode>();

    public IReadOnlyList<GpsAccuracyChoice> GpsAccuracies { get; } = Enum.GetValues<GpsAccuracyChoice>();

    public string ApiAddress => Services.ApiAddress.Display;

    public string SignedInAs => string.IsNullOrEmpty(_session.UserName) ? "Not signed in" : $"{_session.UserName} ({_session.Role})";

    public string DataSource => _data is InMemoryShipmentDataService ? "Sample data (in memory)" : "Live ApexPost API";

    public bool IsPushSupported => _push.IsSupported;

    public bool IsPushNotSupported => !_push.IsSupported;

    public string PushUnsupportedText => PushService.UnsupportedText;

    public ObservableCollection<BranchOffice> Branches { get; } = [];

    public string TopicText => _push.TopicName.Length == 0 ? "Choose your branch to receive its messages" : $"Topic: {_push.TopicName}";

    public string AppVersion => $"Version {AppInfo.Current.VersionString}";

    // The permission is asked here, when the user turns alerts on (not at launch). A refusal is explained and the switch goes back off.
    async partial void OnAlertsEnabledChanged(bool value)
    {
        if (_settingAlerts)
        {
            return;
        }

        _settingAlerts = true;
        try
        {
            if (value)
            {
                var result = await _push.TurnOnAlertsAsync();
                PushMessage = result switch
                {
                    AlertsResult.On => "Alerts are on.",
                    AlertsResult.PermissionDenied => "Alerts are off: notifications are not allowed for this app.",
                    AlertsResult.FirebaseUnavailable => "Alerts could not start. Check that Google Play services is installed and that google-services.json was added (see README).",
                    _ => PushService.UnsupportedText,
                };
                AlertsEnabled = result == AlertsResult.On;
            }
            else
            {
                await _push.TurnOffAlertsAsync();
                PushMessage = "Alerts are off.";
            }

            RefreshToken();
            OnPropertyChanged(nameof(TopicText));
        }
        finally
        {
            _settingAlerts = false;
        }
    }

    async partial void OnTopicEnabledChanged(bool value)
    {
        await _push.SetTopicAsync(value);
        OnPropertyChanged(nameof(TopicText));
    }

    async partial void OnSelectedBranchChanged(BranchOffice? value)
    {
        if (value is not null && value.Code != _push.BranchCode)
        {
            await _push.SetBranchAsync(value.Code);
            OnPropertyChanged(nameof(TopicText));
        }
    }

    /// <summary>Fills the branch list and the token line when the page appears.</summary>
    [RelayCommand]
    private async Task AppearAsync()
    {
        if (Branches.Count == 0)
        {
            foreach (var branch in await _branches.GetAllAsync())
            {
                Branches.Add(branch);
            }
        }

        SelectedBranch = Branches.FirstOrDefault(b => b.Code == _push.BranchCode);
        RefreshToken();
        DeviceIdText = $"Device id: …{TokenStorageService.Tail(await _tokens.GetOrCreateDeviceIdAsync())}";
    }

    private void RefreshToken() => MainThread.BeginInvokeOnMainThread(() =>
        TokenText = _push.TokenTail.Length == 0 ? "No token yet" : $"Token ends …{_push.TokenTail}");

    [RelayCommand]
    private async Task CopyTokenAsync() =>
        PushMessage = await _push.CopyTokenAsync() ? "Token copied." : "There is no token yet. Turn alerts on first.";

    [RelayCommand]
    private Task OpenOutboxAsync() => Navigator.GoToAsync(Routes.Outbox);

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
