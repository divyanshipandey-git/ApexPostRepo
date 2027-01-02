using System.Net;
using System.Text.Json;

namespace ApexPost.Branch.Services.Sync;

/// <summary>Where the entries are kept (Couchbase on the device, a list in the tests).</summary>
public interface IOutboxStore
{
    /// <summary>Entries in the Pending state, oldest first.</summary>
    IReadOnlyList<OutboxEntry> PendingOldestFirst();

    void Save(OutboxEntry entry);

    void Remove(string id);
}

/// <summary>Sends one request to the server. It throws only for a network problem; every HTTP answer is returned.</summary>
public interface IOutboxTransport
{
    Task<OutboxResponse> SendAsync(OutboxRequest request, CancellationToken cancellationToken);
}

/// <summary>The answer to an outbox request. ETag is the shipment version the server reports after a status change.</summary>
public sealed record OutboxResponse(HttpStatusCode StatusCode, string Body, string? ETag = null);

public enum OutboxRunStatus
{
    Done,
    WaitingForRetry,
    SignInRequired,
    AlreadyRunning,
}

public sealed record OutboxRunResult(OutboxRunStatus Status, int Sent, DateTimeOffset? RetryAtUtc);

/// <summary>
/// Sends the waiting entries: oldest first, one at a time, never two runs at once.
/// A network error, a 5xx, a 408 or a 429 is tried again later with a growing wait; a 400 (or any other refusal) marks the entry Failed
/// with its reason and it is not sent again; a 409 marks it Conflict; a 401 pauses everything until the user signs in again.
/// </summary>
public sealed class OutboxProcessor(IOutboxStore store, IOutboxTransport transport, TimeProvider clock)
{
    private readonly SemaphoreSlim _running = new(1, 1);

    /// <summary>Raised after a run that sent at least one entry, with the number sent.</summary>
    public event Action<int>? EntriesSent;

    /// <summary>Raised for every entry the server accepted (including a repeat answered from the stored response).</summary>
    public event Action<OutboxEntry, OutboxResponse>? EntrySent;

    public event Action<OutboxEntry>? EntryFailed;

    public event Action<OutboxEntry>? EntryConflicted;

    public event Action? SignInRequired;

    public bool IsPausedForSignIn { get; private set; }

    /// <summary>Called after the user signed in again.</summary>
    public void ResumeAfterSignIn() => IsPausedForSignIn = false;

    public async Task<OutboxRunResult> RunAsync(CancellationToken cancellationToken = default)
    {
        if (!await _running.WaitAsync(0, cancellationToken))
        {
            return new OutboxRunResult(OutboxRunStatus.AlreadyRunning, 0, null);
        }

        var sent = 0;
        try
        {
            if (IsPausedForSignIn)
            {
                return new OutboxRunResult(OutboxRunStatus.SignInRequired, 0, null);
            }

            while (!cancellationToken.IsCancellationRequested)
            {
                var entry = store.PendingOldestFirst().FirstOrDefault();
                if (entry is null)
                {
                    return new OutboxRunResult(OutboxRunStatus.Done, sent, null);
                }

                var now = clock.GetUtcNow();
                if (entry.NextAttemptAtUtc is { } due && due > now)
                {
                    return new OutboxRunResult(OutboxRunStatus.WaitingForRetry, sent, due);
                }

                OutboxResponse response;
                try
                {
                    response = await transport.SendAsync(OutboxRequestBuilder.Build(entry), cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException && !cancellationToken.IsCancellationRequested)
                {
                    return RetryLater(entry, "No connection to the server", sent);
                }

                var code = (int)response.StatusCode;
                if (code is >= 200 and < 300)
                {
                    store.Remove(entry.Id);
                    sent++;
                    EntrySent?.Invoke(entry, response);
                }
                else if (response.StatusCode == HttpStatusCode.Unauthorized)
                {
                    IsPausedForSignIn = true;
                    SignInRequired?.Invoke();
                    return new OutboxRunResult(OutboxRunStatus.SignInRequired, sent, null);
                }
                else if (response.StatusCode == HttpStatusCode.Conflict)
                {
                    MarkConflict(entry, response.Body);
                }
                else if (code >= 500 || response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests)
                {
                    return RetryLater(entry, $"Server answered {code}", sent);
                }
                else
                {
                    MarkFailed(entry, $"{code}: {ReadReason(response.Body)}");
                }
            }

            return new OutboxRunResult(OutboxRunStatus.Done, sent, null);
        }
        finally
        {
            _running.Release();
            if (sent > 0)
            {
                EntriesSent?.Invoke(sent);
            }
        }
    }

    private OutboxRunResult RetryLater(OutboxEntry entry, string reason, int sent)
    {
        entry.Attempts++;
        entry.LastError = reason;
        if (entry.Attempts >= RetryPolicy.MaxAttempts)
        {
            MarkFailed(entry, $"Gave up after {entry.Attempts} tries. Last problem: {reason}");
            return new OutboxRunResult(OutboxRunStatus.Done, sent, null);
        }

        var retryAt = clock.GetUtcNow() + RetryPolicy.DelayAfter(entry.Attempts);
        entry.NextAttemptAtUtc = retryAt;
        store.Save(entry);
        return new OutboxRunResult(OutboxRunStatus.WaitingForRetry, sent, retryAt);
    }

    private void MarkFailed(OutboxEntry entry, string reason)
    {
        entry.State = OutboxState.Failed;
        entry.LastError = reason;
        entry.NextAttemptAtUtc = null;
        store.Save(entry);
        EntryFailed?.Invoke(entry);
    }

    private void MarkConflict(OutboxEntry entry, string body)
    {
        entry.State = OutboxState.Conflict;
        entry.NextAttemptAtUtc = null;
        entry.LastError = ReadReason(body);
        if (TryParse(body, out var root))
        {
            entry.ServerVersion = Text(root, "currentVersion");
            entry.ServerStatus = Text(root, "currentStatus");
        }

        store.Save(entry);
        EntryConflicted?.Invoke(entry);
    }

    /// <summary>A short reason from a problem-details answer. It never contains more than the server's own title and detail.</summary>
    internal static string ReadReason(string body)
    {
        if (!TryParse(body, out var root))
        {
            return "The server refused the change.";
        }

        var detail = Text(root, "detail");
        if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Object)
        {
            var first = errors.EnumerateObject().Select(p => $"{p.Name}: {FirstText(p.Value)}").FirstOrDefault();
            if (first is not null)
            {
                return first;
            }
        }

        return detail ?? Text(root, "title") ?? "The server refused the change.";
    }

    private static bool TryParse(string body, out JsonElement root)
    {
        root = default;
        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        try
        {
            root = JsonDocument.Parse(body).RootElement.Clone();
            return root.ValueKind == JsonValueKind.Object;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static string? Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string FirstText(JsonElement value) =>
        value.ValueKind == JsonValueKind.Array && value.GetArrayLength() > 0 ? value[0].GetString() ?? string.Empty : value.ToString();
}
