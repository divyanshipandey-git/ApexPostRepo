using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ApexPost.Courier.Console.Models;
using Microsoft.Extensions.Logging;
using Polly.CircuitBreaker;
using Microsoft.Extensions.Options;

namespace ApexPost.Courier.Console.Services;

/// <summary>
/// Sync service that replaces the fake IShipmentUploader from Part A with real API calls.
/// </summary>
public interface ISyncService
{
    event EventHandler<SyncStatusChangedEventArgs>? SyncStatusChanged;
    event EventHandler<int>? PendingScansCountChanged;

    SyncState CurrentStatus { get; }
    DateTimeOffset? LastSyncTime { get; }
    int PendingScansCount { get; }

    Task<SyncResult> SyncPendingScansAsync(CancellationToken cancellationToken = default);
    Task OnConnectivityChangedAsync(bool isConnected, CancellationToken cancellationToken = default);
}

/// <summary>
/// Sync state for the console app (different from Models.SyncStatus to avoid ambiguity).
/// </summary>
public enum SyncState
{
    Idle,
    Syncing,
    Offline,
    CircuitOpen,
    Error
}

public sealed class SyncResult
{
    public int ScansSynced { get; init; }
    public int ScansFailed { get; init; }
    public int ScansSkipped { get; init; }
    /// <summary>Scans left pending to be retried later (for example after a 409 from a concurrent upload).</summary>
    public int ScansDeferred { get; init; }
    public string? ErrorMessage { get; init; }
    public bool IsSuccess => ScansFailed == 0 && string.IsNullOrEmpty(ErrorMessage);
}

public sealed class SyncStatusChangedEventArgs : EventArgs
{
    public SyncState PreviousStatus { get; init; }
    public SyncState CurrentStatus { get; init; }
}

public sealed class SyncService : ISyncService, IDisposable
{
    private readonly IApexApiClient _apiClient;
    private readonly ICourierDatabase _database;
    private readonly IResilienceStateTracker _resilience;
    private readonly ITokenStorage _tokenStorage;
    private readonly ILogger<SyncService> _logger;
    private readonly SyncOptions _options;
    private readonly SemaphoreSlim _syncLock = new(1, 1);
    private readonly CancellationTokenSource _autoSyncCts = new();
    
    private SyncState _currentStatus = SyncState.Idle;
    private DateTimeOffset? _lastSyncTime;
    private int _pendingScansCount = 0;
    private bool _isConnected = true;
    private bool _circuitOpen = false;
    private DateTimeOffset? _circuitOpenedAt;
    private int _consecutiveFailures = 0;

    public event EventHandler<SyncStatusChangedEventArgs>? SyncStatusChanged;
    public event EventHandler<int>? PendingScansCountChanged;

    public SyncState CurrentStatus => _currentStatus;
    public DateTimeOffset? LastSyncTime => _lastSyncTime;
    public int PendingScansCount => _pendingScansCount;

    public SyncService(
        IApexApiClient apiClient,
        ICourierDatabase database,
        IResilienceStateTracker resilience,
        ITokenStorage tokenStorage,
        IOptions<SyncOptions> options,
        ILogger<SyncService> logger)
    {
        _apiClient = apiClient ?? throw new ArgumentNullException(nameof(apiClient));
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _resilience = resilience ?? throw new ArgumentNullException(nameof(resilience));
        _tokenStorage = tokenStorage ?? throw new ArgumentNullException(nameof(tokenStorage));
        _options = options.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _resilience.CircuitStateChanged += OnPollyCircuitChanged;
    }

    // The Polly circuit breaker on the HttpClient is the source of truth for circuit state.
    private void OnPollyCircuitChanged(object? sender, bool isOpen)
    {
        if (isOpen)
        {
            OpenCircuit();
        }
        else
        {
            CloseCircuit("Polly circuit closed");
        }
    }

    /// <summary>Counters and the last error of one sync run.</summary>
    private sealed class SyncTally
    {
        public int Synced;
        public int Skipped;
        public int Failed;
        public int Deferred;
        public string? ErrorMessage;
        public bool AuthenticationFailed;
    }

    public async Task<SyncResult> SyncPendingScansAsync(CancellationToken cancellationToken = default)
    {
        if (!await _syncLock.WaitAsync(0, cancellationToken))
        {
            _logger.LogWarning("Sync already in progress, skipping");
            return new SyncResult { ErrorMessage = "Sync already in progress" };
        }

        try
        {
            SetStatus(SyncState.Syncing);

            var blocked = CheckSyncAllowed();
            if (blocked is not null)
            {
                return blocked;
            }

            _logger.LogInformation("Starting sync of pending scans");

            var pendingScans = await _database.GetPendingScansAsync();
            if (pendingScans.Count == 0)
            {
                _logger.LogInformation("No pending scans to sync");
                SetStatus(SyncState.Idle);
                return new SyncResult { ErrorMessage = string.Empty };
            }

            _logger.LogInformation("Found {Count} pending scans to sync", pendingScans.Count);

            var tally = await UploadAllAsync(pendingScans, cancellationToken);
            return CompleteSync(tally);
        }
        finally
        {
            _syncLock.Release();
        }
    }

    /// <summary>Offline and open-circuit checks. Returns the result to hand back when the sync must not run, otherwise null.</summary>
    private SyncResult? CheckSyncAllowed()
    {
        if (!_isConnected)
        {
            SetStatus(SyncState.Offline);
            return new SyncResult { ErrorMessage = "Device is offline" };
        }

        // Half-open: after the reset timeout let one sync attempt through as a probe.
        if (_circuitOpen && _circuitOpenedAt is { } openedAt
            && DateTimeOffset.UtcNow - openedAt >= _options.CircuitBreakerResetTimeout)
        {
            CloseCircuit("reset timeout elapsed, probing the server");
        }

        if (_circuitOpen)
        {
            SetStatus(SyncState.CircuitOpen);
            return new SyncResult { ErrorMessage = "Circuit breaker is open - server unavailable" };
        }

        return null;
    }

    /// <summary>
    /// One request per shipment (the endpoint is /shipments/{trackingNumber}/scans), at most BatchSize scans per request.
    /// Grouping first guarantees a batch never mixes scans of different shipments.
    /// </summary>
    private List<List<LocalScanDocument>> BuildBatches(IReadOnlyCollection<LocalScanDocument> pendingScans)
    {
        var batchSize = Math.Clamp(_options.BatchSize, 1, 100);
        return pendingScans
            .GroupBy(s => s.TrackingNumber, StringComparer.OrdinalIgnoreCase)
            .SelectMany(g => g.OrderBy(s => s.ScannedAtUtc).Chunk(batchSize).Select(c => c.ToList()))
            .ToList();
    }

    private async Task<SyncTally> UploadAllAsync(IReadOnlyCollection<LocalScanDocument> pendingScans, CancellationToken cancellationToken)
    {
        var tally = new SyncTally();
        var totalProcessed = 0;

        foreach (var batch in BuildBatches(pendingScans))
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!_isConnected || _circuitOpen)
            {
                _logger.LogWarning("Sync interrupted: connected={Connected}, circuitOpen={CircuitOpen}", _isConnected, _circuitOpen);
                break;
            }

            if (await UploadBatchAsync(batch, tally, cancellationToken))
            {
                break;
            }

            totalProcessed += batch.Count;
            UpdatePendingCount(pendingScans.Count - totalProcessed);
        }

        return tally;
    }

    /// <summary>Uploads one batch and records the outcome in <paramref name="tally"/>. Returns true when the whole sync must stop.</summary>
    private async Task<bool> UploadBatchAsync(List<LocalScanDocument> batch, SyncTally tally, CancellationToken cancellationToken)
    {
        var uploadRequest = new ScanUploadRequestDto
        {
            Scans = batch.Select(s => s.ToApiRequest()).ToList()
        };

        try
        {
            var response = await _apiClient.UploadScansAsync(batch[0].TrackingNumber, uploadRequest, cancellationToken);
            await ApplyResponseAsync(batch, response, tally);
            _consecutiveFailures = 0;
        }
        catch (ApiException ex) when (ex.StatusCode == 401)
        {
            _logger.LogWarning("Authentication failed during sync (401), clearing token");
            await _tokenStorage.ClearTokenAsync();
            SetStatus(SyncState.Error);
            tally.AuthenticationFailed = true;
            tally.ErrorMessage = "Authentication failed - please log in again";
            tally.Failed += batch.Count;
            _consecutiveFailures++;
            return true;
        }
        catch (ApiException ex) when (ex.StatusCode == 409)
        {
            // Another upload of the same scans is in progress. Not a failure: the scans stay pending and the
            // next cycle retries them (the server is idempotent, so a repeat is safe).
            _logger.LogInformation("Upload for {Tracking} conflicted (409), will retry later", batch[0].TrackingNumber);
            tally.Deferred += batch.Count;
        }
        catch (ApiException ex) when (ex.StatusCode is 400 or 403 or 404 or 422)
        {
            // Permanent client-side problem: retrying the same request cannot succeed.
            var reason = $"{ex.StatusCode}: {ex.Detail ?? ex.Message}";
            _logger.LogWarning("Batch for {Tracking} rejected by the server ({Reason})", batch[0].TrackingNumber, reason);
            await MarkBatchFailedAsync(batch, reason);
            tally.Failed += batch.Count;
        }
        catch (ApiException ex) when (ex.StatusCode >= 500 || ex.StatusCode == 408)
        {
            _logger.LogWarning("Server error during sync (status {StatusCode}), will retry later", ex.StatusCode);
            tally.Failed += batch.Count;
            RegisterTransientFailure();
        }
        catch (BrokenCircuitException)
        {
            _logger.LogWarning("Circuit breaker is open, stopping sync");
            OpenCircuit();
            tally.ErrorMessage = "Server unavailable - working offline";
            return true;
        }
        catch (HttpRequestException ex)
        {
            _logger.LogError(ex, "Network error during sync");
            tally.Failed += batch.Count;
            tally.ErrorMessage = "Network error - working offline";
            RegisterTransientFailure();
        }
        catch (TaskCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("Sync cancelled");
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error during sync");
            tally.Failed += batch.Count;
            tally.ErrorMessage = ex.Message;
            _consecutiveFailures++;
        }

        return false;
    }

    /// <summary>Updates the local database with the server's answer: accepted scans become synced, rejected ones failed.</summary>
    private async Task ApplyResponseAsync(List<LocalScanDocument> batch, ScanUploadResultDto? response, SyncTally tally)
    {
        if (response is null)
        {
            return;
        }

        tally.Synced += response.Accepted;
        tally.Skipped += response.DuplicatesSkipped;
        tally.Failed += response.Rejected;

        foreach (var scan in batch)
        {
            var rejection = response.RejectionDetails.FirstOrDefault(r => r.ScanId == scan.ScanId);
            if (rejection is null)
            {
                await _database.MarkScanSyncedAsync(scan.ScanId);
            }
            else
            {
                await _database.MarkScanFailedAsync(scan.ScanId, rejection.Reason);
            }
        }
    }

    private async Task MarkBatchFailedAsync(List<LocalScanDocument> batch, string reason)
    {
        foreach (var scan in batch)
        {
            await _database.MarkScanFailedAsync(scan.ScanId, reason);
        }
    }

    /// <summary>Counts a network or server failure and opens the circuit once the threshold is reached.</summary>
    private void RegisterTransientFailure()
    {
        _consecutiveFailures++;
        if (_consecutiveFailures >= _options.CircuitBreakerFailureThreshold)
        {
            OpenCircuit();
        }
    }

    private SyncResult CompleteSync(SyncTally tally)
    {
        var result = new SyncResult
        {
            ScansSynced = tally.Synced,
            ScansSkipped = tally.Skipped,
            ScansDeferred = tally.Deferred,
            ScansFailed = tally.Failed,
            ErrorMessage = tally.ErrorMessage
        };

        if (result.IsSuccess)
        {
            _lastSyncTime = DateTimeOffset.UtcNow;
            _logger.LogInformation("Sync completed successfully: {Synced} synced, {Skipped} skipped, {Failed} failed",
                tally.Synced, tally.Skipped, tally.Failed);
        }
        else
        {
            _logger.LogWarning("Sync completed with errors: {Synced} synced, {Skipped} skipped, {Failed} failed, Error: {Error}",
                tally.Synced, tally.Skipped, tally.Failed, tally.ErrorMessage);
        }

        // A 401 must stay visible as Error (the Sync Status screen colours it); otherwise the service goes back to Idle.
        SetStatus(tally.AuthenticationFailed ? SyncState.Error : SyncState.Idle);
        return result;
    }

    public async Task OnConnectivityChangedAsync(bool isConnected, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Connectivity changed: {IsConnected}", isConnected);
        _isConnected = isConnected;

        if (isConnected && _circuitOpen)
            CloseCircuit("connectivity restored");

        if (isConnected && !_circuitOpen)
        {
            _logger.LogInformation("Connectivity restored, triggering sync");
            SetStatus(SyncState.Idle);
            await SyncPendingScansAsync(cancellationToken);
        }
        else if (!isConnected)
        {
            SetStatus(SyncState.Offline);
        }
    }

    private void SetStatus(SyncState newStatus)
    {
        if (_currentStatus != newStatus)
        {
            var previous = _currentStatus;
            _currentStatus = newStatus;
            
            _logger.LogDebug("Sync status changed: {Previous} -> {Current}", previous, newStatus);
            
            try
            {
                SyncStatusChanged?.Invoke(this, new SyncStatusChangedEventArgs 
                { 
                    PreviousStatus = previous, 
                    CurrentStatus = newStatus 
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error firing SyncStatusChanged event");
            }
        }
    }

    private void UpdatePendingCount(int count)
    {
        _pendingScansCount = count;
        try
        {
            PendingScansCountChanged?.Invoke(this, count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error firing PendingScansCountChanged event");
        }
    }

    private void CloseCircuit(string reason)
    {
        if (!_circuitOpen)
            return;

        _circuitOpen = false;
        _circuitOpenedAt = null;
        _consecutiveFailures = 0;
        _logger.LogInformation("Sync circuit closed: {Reason}", reason);
        if (_currentStatus == SyncState.CircuitOpen)
            SetStatus(_isConnected ? SyncState.Idle : SyncState.Offline);
    }

    private void OpenCircuit()
    {
        if (!_circuitOpen)
        {
            _circuitOpen = true;
            _circuitOpenedAt = DateTimeOffset.UtcNow;
            SetStatus(SyncState.CircuitOpen);
            _logger.LogWarning("Circuit breaker opened - server unavailable after {Threshold} consecutive failures", _options.CircuitBreakerFailureThreshold);
        }
    }

    public void Dispose()
    {
        _resilience.CircuitStateChanged -= OnPollyCircuitChanged;
        _syncLock.Dispose();
        _autoSyncCts.Dispose();
    }
}

public sealed class SyncOptions
{
    /// <summary>Maximum scans per upload request (configuration key <c>Sync:BatchSize</c>).</summary>
    public int BatchSize { get; set; } = 20;
    public int CircuitBreakerFailureThreshold { get; set; } = 3;
    public TimeSpan CircuitBreakerResetTimeout { get; set; } = TimeSpan.FromSeconds(30);
}