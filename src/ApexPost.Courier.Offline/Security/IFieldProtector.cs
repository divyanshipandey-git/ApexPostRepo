namespace ApexPost.Courier.Offline.Security;

/// <summary>
/// Protects individual sensitive text fields before they are written to the offline database.
/// Couchbase Lite Community Edition cannot encrypt the database file, so personal or sensitive free text
/// (scan notes, location) is encrypted per field instead.
/// </summary>
public interface IFieldProtector
{
    /// <summary>Returns an opaque, authenticated ciphertext string for <paramref name="plaintext"/>.</summary>
    string Protect(string plaintext);

    /// <summary>
    /// Reverses <see cref="Protect"/>. A value that was never protected (data written before encryption was
    /// introduced) is returned unchanged so existing offline data stays readable.
    /// </summary>
    string Unprotect(string stored);
}
