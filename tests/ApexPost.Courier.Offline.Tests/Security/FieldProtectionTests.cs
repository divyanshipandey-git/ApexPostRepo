using System.Security.Cryptography;
using ApexPost.Courier.Domain;
using ApexPost.Courier.Offline.Persistence;
using ApexPost.Courier.Offline.Security;
using FluentAssertions;
using Xunit;

namespace ApexPost.Courier.Offline.Tests.Security;

public class FieldProtectionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "apx-sec-" + Guid.NewGuid());
    private static byte[] Key() => RandomNumberGenerator.GetBytes(32);

    public void Dispose()
    {
        GC.SuppressFinalize(this);
        try { Directory.Delete(_dir, true); } catch (IOException) { /* database may still be released */ }
    }

    [Fact]
    public void Protect_then_Unprotect_roundtrips_and_hides_plaintext()
    {
        var p = new AesGcmFieldProtector(Key());
        var cipher = p.Protect("Leave with neighbour at No. 5");
        cipher.Should().StartWith(AesGcmFieldProtector.Prefix).And.NotContain("neighbour");
        p.Unprotect(cipher).Should().Be("Leave with neighbour at No. 5");
    }

    [Fact]
    public void Protect_uses_a_fresh_nonce_each_time()
    {
        var p = new AesGcmFieldProtector(Key());
        p.Protect("same").Should().NotBe(p.Protect("same"));
    }

    [Fact]
    public void Unprotect_passes_legacy_plaintext_through()
        => new AesGcmFieldProtector(Key()).Unprotect("old unencrypted note").Should().Be("old unencrypted note");

    [Fact]
    public void Tampered_ciphertext_is_rejected()
    {
        var p = new AesGcmFieldProtector(Key());
        var c = p.Protect("secret");
        var bytes = Convert.FromBase64String(c[AesGcmFieldProtector.Prefix.Length..]);
        bytes[^1] ^= 0xFF;
        var tampered = AesGcmFieldProtector.Prefix + Convert.ToBase64String(bytes);
        Action act = () => p.Unprotect(tampered);
        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Wrong_key_cannot_decrypt()
    {
        var c = new AesGcmFieldProtector(Key()).Protect("secret");
        Action act = () => new AesGcmFieldProtector(Key()).Unprotect(c);
        act.Should().Throw<CryptographicException>();
    }

    [Fact]
    public void Key_must_be_32_bytes()
    {
        Action act = () => new AesGcmFieldProtector(new byte[16]);
        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public async Task Repository_stores_notes_and_location_encrypted_but_returns_plaintext()
    {
        using var db = new CourierDatabase(_dir);
        var protector = new AesGcmFieldProtector(Key());
        var repo = new CouchbaseScanRepository(db, null, protector);
        var scan = ShipmentScan.Create("APX-12345678", ScanType.Delivered, "COURIER-001", "12 Fictional Road", DateTimeOffset.UtcNow, "Gate code 4711");

        await repo.CreateAsync(scan);

        // What is physically stored: notes/location are ciphertext, routing fields stay queryable.
        var raw = db.DefaultCollection.GetDocument(scan.Id)!;
        raw.GetString("notes").Should().StartWith(AesGcmFieldProtector.Prefix).And.NotContain("4711");
        raw.GetString("location").Should().StartWith(AesGcmFieldProtector.Prefix).And.NotContain("Fictional");
        raw.GetString("trackingNumber").Should().Be("APX-12345678");

        // What the app sees: plaintext again, via get-by-id and via query.
        (await repo.GetByIdAsync(scan.Id))!.Notes.Should().Be("Gate code 4711");
        var byTracking = await repo.GetByTrackingNumberAsync("APX-12345678");
        byTracking.Should().ContainSingle().Which.Location.Should().Be("12 Fictional Road");
    }
}
