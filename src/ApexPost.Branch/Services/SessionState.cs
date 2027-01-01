using CommunityToolkit.Mvvm.ComponentModel;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Security;

namespace ApexPost.Branch.Services;

/// <summary>
/// The signed-in session. The JWT is kept in memory and in SecureStorage (through <see cref="TokenStorageService"/>,
/// never in preferences, a file or a log), so a restart of the app, even without a connection, keeps the user signed in until the
/// token expires. Signing out, or any 401 from the API, ends the session and deletes the stored token.
/// </summary>
public sealed class SessionState(TokenStorageService storage) : ObservableObject
{
    private string? _token;
    private string _userName = string.Empty;
    private string _role = string.Empty;

    /// <summary>Raised on the calling thread when the session ends because of a 401; carries the message for the sign-in page.</summary>
    public event Action<string>? SessionExpired;

    /// <summary>Raised after a sign-in, so sending can continue after a 401 paused it.</summary>
    public event Action? SessionStarted;

    /// <summary>The bearer token for the API, or null when nobody is signed in.</summary>
    public string? Token => _token;

    public bool IsSignedIn => _token is not null;

    public string UserName
    {
        get => _userName;
        private set => SetProperty(ref _userName, value);
    }

    public string Role
    {
        get => _role;
        private set => SetProperty(ref _role, value);
    }

    public DateTimeOffset ExpiresAtUtc { get; private set; }

    public void Start(string token, SessionInfo info)
    {
        _token = token;
        ExpiresAtUtc = info.ExpiresAtUtc;
        UserName = info.UserName;
        Role = info.Role;
        OnPropertyChanged(nameof(IsSignedIn));
        _ = storage.SaveTokenAsync(token);
        SessionStarted?.Invoke();
    }

    /// <summary>
    /// Called once when the app starts: moves an old Preferences token into SecureStorage, then signs the user in again from the
    /// stored token if it is still valid. Anything unreadable or expired is deleted and the user signs in normally.
    /// </summary>
    public async Task<bool> RestoreAsync()
    {
        await storage.MigrateLegacyTokensAsync();
        var token = await storage.GetTokenAsync();
        var info = JwtReader.TryRead(token);
        if (token is null || info is null || info.ExpiresAtUtc <= DateTimeOffset.UtcNow)
        {
            storage.ClearToken();
            return false;
        }

        _token = token;
        ExpiresAtUtc = info.ExpiresAtUtc;
        UserName = info.UserName;
        Role = info.Role;
        OnPropertyChanged(nameof(IsSignedIn));
        SessionStarted?.Invoke();
        return true;
    }

    /// <summary>Signs out on purpose (Settings, flyout).</summary>
    public void Clear()
    {
        _token = null;
        storage.ClearToken();
        UserName = string.Empty;
        Role = string.Empty;
        OnPropertyChanged(nameof(IsSignedIn));
    }

    /// <summary>The API answered 401: drop the token and tell the app to return to the sign-in page.</summary>
    public void Expire()
    {
        if (_token is null)
        {
            return;
        }

        Clear();
        SessionExpired?.Invoke("Session expired. Please sign in again.");
    }
}
