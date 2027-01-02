using ApexPost.Branch.Data;
using ApexPost.Branch.Models;
using ApexPost.Branch.Services.Sync;

namespace ApexPost.Branch.Services;

/// <summary>
/// Decides when the outbox is sent and tells the user what happened. Sending starts when the connection comes back, when the app
/// comes back to the front, after a sign-in that follows a 401, when an entry is saved, when the wait of a failed try is over,
/// and from the Send now button. The <see cref="OutboxProcessor"/> does the sending itself (one entry at a time, oldest first).
/// </summary>
public sealed class OutboxService : IDisposable
{
    private readonly OutboxRepository _repository;
    private readonly ShipmentCacheRepository _cache;
    private readonly OutboxProcessor _processor;
    private readonly NotificationService _notifications;
    private readonly ConnectivityMonitor _network;
    private readonly SessionState _session;
    private readonly TimeProvider _clock;
    private CancellationTokenSource? _retryTimer;

    public OutboxService(
        OutboxRepository repository,
        ShipmentCacheRepository cache,
        HttpOutboxTransport transport,
        NotificationService notifications,
        ConnectivityMonitor network,
        SessionState session,
        TimeProvider clock)
    {
        _repository = repository;
        _cache = cache;
        _notifications = notifications;
        _network = network;
        _session = session;
        _clock = clock;
        _processor = new OutboxProcessor(repository, transport, clock);

        _processor.EntrySent += OnEntrySent;
        _processor.EntriesSent += OnEntriesSent;
        _processor.EntryFailed += OnEntryFailed;
        _processor.EntryConflicted += OnEntryConflicted;
        _processor.SignInRequired += OnSignInRequired;
        _network.Changed += OnNetworkChanged;
        _session.SessionStarted += OnSessionStarted;
    }

    /// <summary>The number shown as "Waiting to send (n)".</summary>
    public int WaitingCount => _repository.CountWaiting();

    public IReadOnlyList<OutboxEntry> Entries() => _repository.All();

    public ChangeSubscription Subscribe(Action onChanged) => _repository.Subscribe(onChanged);

    /// <summary>The Send now button. It does nothing while offline or signed out, and says so instead of failing silently.</summary>
    public async Task<string?> SendNowAsync()
    {
        if (!_network.IsOnline)
        {
            return "There is no connection. The changes stay on this phone and are sent when it comes back.";
        }

        if (!_session.IsSignedIn)
        {
            return "Sign in again to send the waiting changes.";
        }

        await RunAsync();
        return null;
    }

    /// <summary>Called after a new entry was saved.</summary>
    public void Kick() => _ = RunAsync();

    /// <summary>Called when the app comes back to the front.</summary>
    public void OnAppResumed() => _ = RunAsync();

    /// <summary>The user keeps the server's version: the local change is dropped and the cache follows the server.</summary>
    public void KeepServerVersion(string entryId)
    {
        var entry = _repository.Get(entryId);
        if (entry is null)
        {
            return;
        }

        if (entry.Operation == OutboxOperation.UpdateStatus && Enum.TryParse<ShipmentStatus>(entry.ServerStatus, out var status))
        {
            _cache.SetStatus(entry.TrackingNumber, status, entry.ServerVersion);
        }

        _repository.Remove(entryId);
    }

    /// <summary>The user sends their own change again, against the version the server has now.</summary>
    public void SendMineAgain(string entryId)
    {
        var entry = _repository.Get(entryId);
        if (entry is null)
        {
            return;
        }

        entry.BaseVersion = entry.ServerVersion ?? entry.BaseVersion;
        entry.State = OutboxState.Pending;
        entry.Attempts = 0;
        entry.NextAttemptAtUtc = null;
        entry.LastError = null;
        _repository.Save(entry);
        Kick();
    }

    /// <summary>Removes an entry the server refused (Failed) after the user has read the reason.</summary>
    public void Discard(string entryId) => _repository.Remove(entryId);

    private async Task RunAsync()
    {
        if (!_network.IsOnline || !_session.IsSignedIn)
        {
            return;
        }

        var result = await _processor.RunAsync();
        ScheduleRetry(result);
    }

    private void ScheduleRetry(OutboxRunResult result)
    {
        if (result.Status != OutboxRunStatus.WaitingForRetry || result.RetryAtUtc is not { } at)
        {
            return;
        }

        _retryTimer?.Cancel();
        _retryTimer = new CancellationTokenSource();
        var token = _retryTimer.Token;
        var wait = at - _clock.GetUtcNow();
        _ = Task.Delay(wait > TimeSpan.Zero ? wait : TimeSpan.Zero, token).ContinueWith(
            _ => RunAsync(),
            token,
            TaskContinuationOptions.OnlyOnRanToCompletion,
            TaskScheduler.Default);
    }

    private void OnEntrySent(OutboxEntry entry, OutboxResponse response)
    {
        if (entry.Operation != OutboxOperation.UpdateStatus || response.ETag is not { } version)
        {
            return;
        }

        // The server has a new version now: the cache keeps it, and the changes still waiting for this shipment are made against it.
        _cache.SetVersion(entry.TrackingNumber, version);
        foreach (var waiting in _repository.PendingOldestFirst().Where(e => e.Operation == OutboxOperation.UpdateStatus
                     && e.TrackingNumber == entry.TrackingNumber && e.BaseVersion == entry.BaseVersion))
        {
            waiting.BaseVersion = version;
            _repository.Save(waiting);
        }
    }

    private void OnEntriesSent(int count) =>
        _notifications.Post(
            "Changes sent",
            count == 1 ? "1 change was sent to the server." : $"{count} changes were sent to the server.");

    private void OnEntryFailed(OutboxEntry entry) =>
        _notifications.Post("A change was refused", $"{entry.Describe()}: {entry.LastError}", entry.TrackingNumber);

    private void OnEntryConflicted(OutboxEntry entry) =>
        _notifications.Post(
            "Conflict",
            $"{entry.TrackingNumber} was changed on the server (now {entry.ServerStatus ?? "different"}). Open Waiting to send to choose.",
            entry.TrackingNumber);

    private void OnSignInRequired() =>
        _notifications.Post("Sign in again", "The waiting changes are sent after you sign in.", showBanner: true);

    private void OnNetworkChanged(bool online)
    {
        if (online)
        {
            _notifications.Post("Back online", WaitingCount > 0 ? $"Sending {WaitingCount} waiting changes." : "The connection is back.");
            _ = RunAsync();
        }
        else
        {
            _notifications.Post("You are offline", "Changes are saved on this phone and sent when the connection is back.");
        }
    }

    private void OnSessionStarted()
    {
        _processor.ResumeAfterSignIn();
        _ = RunAsync();
    }

    public void Dispose()
    {
        _retryTimer?.Cancel();
        _network.Changed -= OnNetworkChanged;
        _session.SessionStarted -= OnSessionStarted;
    }
}
