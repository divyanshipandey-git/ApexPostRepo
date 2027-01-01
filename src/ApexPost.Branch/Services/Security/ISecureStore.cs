namespace ApexPost.Branch.Services.Security;

/// <summary>The device's secret storage (Android Keystore, Windows data protection). The MAUI implementation wraps SecureStorage.</summary>
public interface ISecureStore
{
    Task<string?> GetAsync(string key);

    Task SetAsync(string key, string value);

    bool Remove(string key);

    void RemoveAll();
}

/// <summary>The plain, unencrypted settings (Preferences). Only used to find and delete a token an earlier version left there.</summary>
public interface ILegacySettings
{
    bool ContainsKey(string key);

    string? Get(string key);

    void Remove(string key);
}
