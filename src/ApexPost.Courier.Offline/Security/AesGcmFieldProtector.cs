using System.Security.Cryptography;
using System.Text;

namespace ApexPost.Courier.Offline.Security;

/// <summary>
/// AES-256-GCM field encryption. Stored format: <c>enc1:</c> + base64(nonce[12] | tag[16] | ciphertext).
/// A fresh random nonce is used for every value; tampering is detected by the GCM tag.
/// The key must come from a protected store (see the DPAPI key store in the courier console); it is never hard coded.
/// </summary>
public sealed class AesGcmFieldProtector : IFieldProtector
{
    public const string Prefix = "enc1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;

    private readonly byte[] _key;

    public AesGcmFieldProtector(byte[] key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (key.Length != 32) throw new ArgumentException("An AES-256 key must be exactly 32 bytes.", nameof(key));
        _key = (byte[])key.Clone();
    }

    public string Protect(string plaintext)
    {
        ArgumentNullException.ThrowIfNull(plaintext);
        var data = Encoding.UTF8.GetBytes(plaintext);
        var nonce = RandomNumberGenerator.GetBytes(NonceSize);
        var cipher = new byte[data.Length];
        var tag = new byte[TagSize];
        using var aes = new AesGcm(_key, TagSize);
        aes.Encrypt(nonce, data, cipher, tag);

        var blob = new byte[NonceSize + TagSize + cipher.Length];
        nonce.CopyTo(blob, 0);
        tag.CopyTo(blob, NonceSize);
        cipher.CopyTo(blob, NonceSize + TagSize);
        return Prefix + Convert.ToBase64String(blob);
    }

    public string Unprotect(string stored)
    {
        ArgumentNullException.ThrowIfNull(stored);
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal)) return stored; // legacy plain value

        var blob = Convert.FromBase64String(stored[Prefix.Length..]);
        if (blob.Length < NonceSize + TagSize) throw new CryptographicException("Protected value is too short.");

        var nonce = blob.AsSpan(0, NonceSize);
        var tag = blob.AsSpan(NonceSize, TagSize);
        var cipher = blob.AsSpan(NonceSize + TagSize);
        var plain = new byte[cipher.Length];
        using var aes = new AesGcm(_key, TagSize);
        aes.Decrypt(nonce, cipher, tag, plain); // throws CryptographicException when tampered
        return Encoding.UTF8.GetString(plain);
    }
}
