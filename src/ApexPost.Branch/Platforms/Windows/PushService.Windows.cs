namespace ApexPost.Branch.Services.Push;

// Firebase has no Windows support: every call here does nothing, and Settings says so.
public sealed partial class PushService
{
    private static partial bool PlatformIsSupported() => false;

    private partial void PlatformAttach()
    {
    }

    private partial Task<bool> PlatformStartAsync() => Task.FromResult(false);

    private partial Task<string?> PlatformGetTokenAsync() => Task.FromResult<string?>(null);

    private partial Task PlatformSubscribeAsync(string topic) => Task.CompletedTask;

    private partial Task PlatformUnsubscribeAsync(string topic) => Task.CompletedTask;
}
