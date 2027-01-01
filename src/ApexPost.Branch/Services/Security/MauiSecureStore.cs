namespace ApexPost.Branch.Services.Security;

public sealed class MauiSecureStore : ISecureStore
{
    public Task<string?> GetAsync(string key) => SecureStorage.Default.GetAsync(key);

    public Task SetAsync(string key, string value) => SecureStorage.Default.SetAsync(key, value);

    public bool Remove(string key) => SecureStorage.Default.Remove(key);

    public void RemoveAll() => SecureStorage.Default.RemoveAll();
}

public sealed class MauiLegacySettings : ILegacySettings
{
    public bool ContainsKey(string key) => Preferences.Default.ContainsKey(key);

    public string? Get(string key) => Preferences.Default.Get<string?>(key, null);

    public void Remove(string key) => Preferences.Default.Remove(key);
}
