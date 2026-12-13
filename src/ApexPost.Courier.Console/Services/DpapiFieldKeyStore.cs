using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using ApexPost.Courier.Offline.Security;

namespace ApexPost.Courier.Console.Services;

/// <summary>
/// Creates the field encryption key for the offline scan database. The 256-bit key is generated randomly on first
/// use and stored only in DPAPI-protected form (<see cref="DataProtectionScope.CurrentUser"/>), so it is bound to the
/// Windows user and never appears in source, configuration or logs.
/// </summary>
[SupportedOSPlatform("windows")]
public static class DpapiFieldKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("ApexPost-Courier-Field-Key-v1");

    public static IFieldProtector CreateProtector(string keyFilePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(keyFilePath);
        return new AesGcmFieldProtector(LoadOrCreateKey(keyFilePath));
    }

    public static string DefaultKeyFilePath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ApexPost", "courier-field.key");

    internal static byte[] LoadOrCreateKey(string path)
    {
        if (File.Exists(path))
        {
            return ProtectedData.Unprotect(File.ReadAllBytes(path), Entropy, DataProtectionScope.CurrentUser);
        }

        var key = RandomNumberGenerator.GetBytes(32);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, ProtectedData.Protect(key, Entropy, DataProtectionScope.CurrentUser));
        return key;
    }
}
