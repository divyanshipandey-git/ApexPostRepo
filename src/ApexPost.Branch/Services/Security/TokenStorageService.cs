namespace ApexPost.Branch.Services.Security;

/// <summary>
/// The only place that reads or writes the sign-in token and the device id. Both live in SecureStorage, never in Preferences,
/// a file, the Couchbase database or a log. If the secure store throws or gives nothing back (for example after a restore to a
/// new phone, or a changed lock screen), everything stored is cleared and the caller sends the user to the sign-in page;
/// the app does not crash.
/// </summary>
public sealed class TokenStorageService(ISecureStore secure, ILegacySettings legacy)
{
    public const string TokenKey = "apexpost.auth.token";
    public const string DeviceIdKey = "apexpost.device.id";

    /// <summary>Preferences keys an earlier version may have used for the token. The values are only ever deleted, never logged.</summary>
    internal static readonly string[] LegacyTokenKeys = ["branch.token", "branch.auth-token", "auth.token", "token"];

    public async Task SaveTokenAsync(string token)
    {
        try
        {
            await secure.SetAsync(TokenKey, token);
        }
        catch (Exception ex) when (IsStorageProblem(ex))
        {
            ClearAll();
        }
    }

    /// <summary>The saved token, or null when there is none or the secure store cannot be read (it is then cleared).</summary>
    public async Task<string?> GetTokenAsync()
    {
        try
        {
            var token = await secure.GetAsync(TokenKey);
            return string.IsNullOrWhiteSpace(token) ? null : token;
        }
        catch (Exception ex) when (IsStorageProblem(ex))
        {
            ClearAll();
            return null;
        }
    }

    public void ClearToken()
    {
        try
        {
            secure.Remove(TokenKey);
        }
        catch (Exception ex) when (IsStorageProblem(ex))
        {
            ClearAll();
        }
    }

    /// <summary>One random id per install, made on first use. It is sent with every outbox request.</summary>
    public async Task<string> GetOrCreateDeviceIdAsync()
    {
        try
        {
            var existing = await secure.GetAsync(DeviceIdKey);
            if (!string.IsNullOrWhiteSpace(existing))
            {
                return existing;
            }

            var created = Guid.NewGuid().ToString("N");
            await secure.SetAsync(DeviceIdKey, created);
            return created;
        }
        catch (Exception ex) when (IsStorageProblem(ex))
        {
            ClearAll();
            return Guid.NewGuid().ToString("N");
        }
    }

    /// <summary>The last 6 characters, which is all Settings shows.</summary>
    public static string Tail(string value) => value.Length <= 6 ? value : value[^6..];

    /// <summary>
    /// Moves a token that an earlier version left in Preferences into SecureStorage and deletes the old value.
    /// A token already in the secure store is kept. Returns how many old values were removed.
    /// </summary>
    public async Task<int> MigrateLegacyTokensAsync()
    {
        var removed = 0;
        foreach (var key in LegacyTokenKeys.Where(legacy.ContainsKey))
        {
            var old = legacy.Get(key);
            if (!string.IsNullOrWhiteSpace(old) && await GetTokenAsync() is null)
            {
                await SaveTokenAsync(old);
            }

            legacy.Remove(key);
            removed++;
        }

        return removed;
    }

    private void ClearAll()
    {
        try
        {
            secure.RemoveAll();
        }
        catch (Exception ex) when (IsStorageProblem(ex))
        {
            // Nothing more can be done; the next sign-in writes a fresh value.
        }
    }

    private static bool IsStorageProblem(Exception ex) => ex is not OutOfMemoryException and not OperationCanceledException;
}
