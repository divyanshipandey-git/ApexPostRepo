using ApexPost.Branch.Services.Security;

namespace ApexPost.Branch.Tests;

public sealed class TokenStorageServiceTests
{
    private sealed class FakeSecureStore : ISecureStore
    {
        public Dictionary<string, string> Values { get; } = [];

        public bool Throw { get; set; }

        public int RemoveAllCalls { get; private set; }

        public Task<string?> GetAsync(string key) =>
            Throw ? throw new InvalidOperationException("keystore unavailable") : Task.FromResult(Values.GetValueOrDefault(key));

        public Task SetAsync(string key, string value)
        {
            if (Throw)
            {
                throw new InvalidOperationException("keystore unavailable");
            }

            Values[key] = value;
            return Task.CompletedTask;
        }

        public bool Remove(string key) => Values.Remove(key);

        public void RemoveAll()
        {
            RemoveAllCalls++;
            Values.Clear();
        }
    }

    private sealed class FakeLegacySettings : ILegacySettings
    {
        public Dictionary<string, string> Values { get; } = [];

        public bool ContainsKey(string key) => Values.ContainsKey(key);

        public string? Get(string key) => Values.GetValueOrDefault(key);

        public void Remove(string key) => Values.Remove(key);
    }

    private static (TokenStorageService Service, FakeSecureStore Secure, FakeLegacySettings Legacy) Create()
    {
        var secure = new FakeSecureStore();
        var legacy = new FakeLegacySettings();
        return (new TokenStorageService(secure, legacy), secure, legacy);
    }

    [Fact]
    public async Task TokenRoundTrips_ThroughTheSecureStore()
    {
        var (service, secure, _) = Create();

        await service.SaveTokenAsync("abc.def.ghi");

        Assert.Equal("abc.def.ghi", await service.GetTokenAsync());
        Assert.Equal("abc.def.ghi", secure.Values[TokenStorageService.TokenKey]);
    }

    [Fact]
    public async Task NothingStored_GivesNull()
    {
        var (service, _, _) = Create();

        Assert.Null(await service.GetTokenAsync());
    }

    [Fact]
    public async Task WhenTheSecureStoreThrows_TheTokenIsNullAndEverythingIsCleared_WithoutACrash()
    {
        var (service, secure, _) = Create();
        secure.Values[TokenStorageService.TokenKey] = "abc.def.ghi";
        secure.Throw = true;

        var token = await service.GetTokenAsync();

        Assert.Null(token);
        Assert.Equal(1, secure.RemoveAllCalls);
        Assert.Empty(secure.Values);
    }

    [Fact]
    public async Task SavingWhenTheSecureStoreThrows_DoesNotCrash()
    {
        var (service, secure, _) = Create();
        secure.Throw = true;

        await service.SaveTokenAsync("abc.def.ghi");

        Assert.Equal(1, secure.RemoveAllCalls);
    }

    [Fact]
    public async Task ClearToken_RemovesOnlyTheToken()
    {
        var (service, _, _) = Create();
        await service.SaveTokenAsync("abc.def.ghi");
        var deviceId = await service.GetOrCreateDeviceIdAsync();

        service.ClearToken();

        Assert.Null(await service.GetTokenAsync());
        Assert.Equal(deviceId, await service.GetOrCreateDeviceIdAsync());
    }

    [Fact]
    public async Task DeviceId_IsCreatedOnceAndKept()
    {
        var (service, _, _) = Create();

        var first = await service.GetOrCreateDeviceIdAsync();
        var second = await service.GetOrCreateDeviceIdAsync();

        Assert.Equal(first, second);
        Assert.Equal(32, first.Length);
    }

    [Fact]
    public void Tail_ShowsOnlyTheLastSixCharacters()
    {
        Assert.Equal("ef0123", TokenStorageService.Tail("abcdef0123"));
        Assert.Equal("abc", TokenStorageService.Tail("abc"));
    }

    [Fact]
    public async Task OldPreferencesToken_IsMovedToTheSecureStoreAndDeleted()
    {
        var (service, _, legacy) = Create();
        legacy.Values["branch.token"] = "old.jwt.value";

        var removed = await service.MigrateLegacyTokensAsync();

        Assert.Equal(1, removed);
        Assert.Empty(legacy.Values);
        Assert.Equal("old.jwt.value", await service.GetTokenAsync());
    }

    [Fact]
    public async Task OldPreferencesToken_DoesNotReplaceAnExistingSecureToken()
    {
        var (service, _, legacy) = Create();
        await service.SaveTokenAsync("new.jwt.value");
        legacy.Values["token"] = "old.jwt.value";

        await service.MigrateLegacyTokensAsync();

        Assert.Empty(legacy.Values);
        Assert.Equal("new.jwt.value", await service.GetTokenAsync());
    }

    [Fact]
    public async Task NothingToMigrate_RemovesNothing()
    {
        var (service, _, _) = Create();

        Assert.Equal(0, await service.MigrateLegacyTokensAsync());
    }
}
