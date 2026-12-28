using CommunityToolkit.Mvvm.ComponentModel;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

/// <summary>
/// The signed-in session. The JWT is kept in memory only (never written to disk, preferences or logs): closing the
/// app, signing out, or any 401 from the API ends the session.
/// </summary>
public sealed class SessionState : ObservableObject
{
    private string? _token;
    private string _userName = string.Empty;
    private string _role = string.Empty;

    /// <summary>Raised on the calling thread when the session ends because of a 401; carries the message for the sign-in page.</summary>
    public event Action<string>? SessionExpired;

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
    }

    /// <summary>Signs out on purpose (Settings, flyout).</summary>
    public void Clear()
    {
        _token = null;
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
