using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Device;

namespace ApexPost.Branch.Services.Push;

public enum AlertsResult
{
    /// <summary>Alerts are on: the device has a token and is subscribed to its branch topic.</summary>
    On,

    /// <summary>The user refused the notification permission (the explanation and the way to Android settings were shown already).</summary>
    PermissionDenied,

    /// <summary>Firebase could not start (for example Google Play services is missing or google-services.json was not added).</summary>
    FirebaseUnavailable,

    /// <summary>This platform has no Firebase (Windows).</summary>
    NotSupported,
}

/// <summary>
/// Firebase Cloud Messaging for the Branch app. The shared part holds the rules (when the permission is asked, the topic name, what is
/// saved); the part under Platforms/Android talks to Firebase, and Windows has a version that reports "not supported", because Firebase
/// has no Windows support. The full token is never logged or shown: Settings shows its last 6 characters, and Copy token puts it on
/// the clipboard only when the user presses the button.
/// </summary>
public sealed partial class PushService(NotificationService notifications, NotificationOpener opener)
{
    public const string UnsupportedText =
        "Firebase messages are available on Android only. The Notifications page and the app's own alerts work on Windows too.";

    private const string AlertsKey = "push.alerts-on";
    private const string TopicKey = "push.topic-on";
    private const string BranchKey = "push.branch";

    private string? _token;
    private string? _lastMessageKey;
    private DateTimeOffset _lastMessageAt;

    /// <summary>False on Windows.</summary>
    public bool IsSupported => PlatformIsSupported();

    public bool AlertsOn
    {
        get => IsSupported && Preferences.Default.Get(AlertsKey, false);
        private set => Preferences.Default.Set(AlertsKey, value);
    }

    /// <summary>Whether the phone is subscribed to the branch topic (a switch in Settings).</summary>
    public bool TopicOn
    {
        get => Preferences.Default.Get(TopicKey, true);
        private set => Preferences.Default.Set(TopicKey, value);
    }

    /// <summary>The code of the branch whose messages this phone receives, for example "derby".</summary>
    public string BranchCode
    {
        get => Preferences.Default.Get(BranchKey, string.Empty);
        private set => Preferences.Default.Set(BranchKey, value);
    }

    public string TopicName => string.IsNullOrEmpty(BranchCode) ? string.Empty : $"branch-{BranchCode}";

    /// <summary>The last 6 characters of the token, or an empty string when there is none.</summary>
    public string TokenTail => _token is { Length: > 0 } token ? Security.TokenStorageService.Tail(token) : string.Empty;

    public event Action? TokenChanged;

    /// <summary>Starts listening for messages. It is cheap and safe to call on every platform.</summary>
    public void Attach() => PlatformAttach();

    /// <summary>
    /// The user turned alerts on. The notification permission is asked only now, never at launch. After a refusal the reason is
    /// explained and Android's settings are offered; the switch stays off.
    /// </summary>
    public async Task<AlertsResult> TurnOnAlertsAsync()
    {
        if (!IsSupported)
        {
            return AlertsResult.NotSupported;
        }

        if (await PermissionService.EnsureNotificationsAsync() != PermissionOutcome.Granted)
        {
            AlertsOn = false;
            return AlertsResult.PermissionDenied;
        }

        if (!await PlatformStartAsync())
        {
            AlertsOn = false;
            return AlertsResult.FirebaseUnavailable;
        }

        AlertsOn = true;
        _token = await PlatformGetTokenAsync();
        TokenChanged?.Invoke();
        await SubscribeToBranchTopicAsync();
        return AlertsResult.On;
    }

    public async Task TurnOffAlertsAsync()
    {
        AlertsOn = false;
        await UnsubscribeFromBranchTopicAsync();
    }

    /// <summary>Called at start-up when alerts were already on: reads the token again (it can change) and re-subscribes.</summary>
    public async Task RefreshAsync()
    {
        if (!AlertsOn || !await PlatformStartAsync())
        {
            return;
        }

        _token = await PlatformGetTokenAsync();
        TokenChanged?.Invoke();
        await SubscribeToBranchTopicAsync();
    }

    public async Task SetBranchAsync(string branchCode)
    {
        await UnsubscribeFromBranchTopicAsync();
        BranchCode = branchCode;
        if (AlertsOn)
        {
            await SubscribeToBranchTopicAsync();
        }
    }

    public async Task SetTopicAsync(bool on)
    {
        TopicOn = on;
        if (on && AlertsOn)
        {
            await SubscribeToBranchTopicAsync();
        }
        else if (!on)
        {
            await UnsubscribeFromBranchTopicAsync();
        }
    }

    /// <summary>Copies the full token to the clipboard. Only the Copy token button calls this.</summary>
    public async Task<bool> CopyTokenAsync()
    {
        if (string.IsNullOrEmpty(_token))
        {
            return false;
        }

        await Clipboard.Default.SetTextAsync(_token);
        return true;
    }

    private async Task SubscribeToBranchTopicAsync()
    {
        if (TopicOn && TopicName.Length > 0)
        {
            await PlatformSubscribeAsync(TopicName);
        }
    }

    private async Task UnsubscribeFromBranchTopicAsync()
    {
        if (TopicName.Length > 0)
        {
            await PlatformUnsubscribeAsync(TopicName);
        }
    }

    // ---- called by the Android part

    /// <summary>A message arrived while the app was open (foreground): it is saved and shown as a banner.</summary>
    internal void OnMessageReceived(string? title, string? body, IDictionary<string, string>? data)
    {
        if (!AlertsOn || IsRepeat(title, body))
        {
            return;
        }

        notifications.Post(title ?? "ApexPost", body ?? string.Empty, TrackingFrom(data), NotificationSource.Push);
    }

    /// <summary>
    /// The user tapped a message in the notification shade. With the app in the background or closed the system showed it, so the app
    /// only learns about it now: it is saved (already read) and its shipment, or the Notifications page, is opened.
    /// </summary>
    internal async Task OnMessageTappedAsync(string? title, string? body, IDictionary<string, string>? data)
    {
        var trackingNumber = TrackingFrom(data);
        if (!IsRepeat(title, body))
        {
            var saved = notifications.Post(title ?? "ApexPost", body ?? string.Empty, trackingNumber, NotificationSource.Push, showBanner: false);
            notifications.MarkRead(saved.Id);
        }

        await opener.OpenAsync(trackingNumber);
    }

    internal void OnTokenRefreshed(string token)
    {
        _token = token;
        TokenChanged?.Invoke();
    }

    private static string? TrackingFrom(IDictionary<string, string>? data) =>
        data is not null && data.TryGetValue("trackingNumber", out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : null;

    // Firebase can report the same message more than once (received and tapped); the same text within a few seconds counts once.
    private bool IsRepeat(string? title, string? body)
    {
        var key = $"{title}|{body}";
        var now = DateTimeOffset.UtcNow;
        var repeat = key == _lastMessageKey && now - _lastMessageAt < TimeSpan.FromSeconds(5);
        _lastMessageKey = key;
        _lastMessageAt = now;
        return repeat;
    }

    // ---- implemented per platform (Platforms/Android/PushService.Android.cs, Platforms/Windows/PushService.Windows.cs)

    private static partial bool PlatformIsSupported();

    private partial void PlatformAttach();

    private partial Task<bool> PlatformStartAsync();

    private partial Task<string?> PlatformGetTokenAsync();

    private partial Task PlatformSubscribeAsync(string topic);

    private partial Task PlatformUnsubscribeAsync(string topic);
}
