using System.Collections.Concurrent;

namespace ApexPost.Api.Services;

/// <summary>
/// Temporary account lockout for <c>POST /auth/login</c>. After <see cref="MaxFailures"/> failed sign-ins for the same e-mail
/// inside <see cref="FailureWindow"/> the e-mail is locked for <see cref="LockDuration"/>, even for the correct password.
/// The counter is kept per submitted e-mail whether or not an account exists, so a lockout never reveals that an account exists.
/// The state lives in memory (one API instance): a restart clears it, and the per-IP rate limit still applies on top.
/// </summary>
public sealed class LoginLockout(TimeProvider clock)
{
    public const int MaxFailures = 5;
    public static readonly TimeSpan FailureWindow = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);
    private const int MaxTrackedEmails = 10_000;

    private sealed record Entry(int Failures, DateTimeOffset FirstFailure, DateTimeOffset? LockedUntil);

    private readonly ConcurrentDictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The time left on the lock, or null when the e-mail may try to sign in.</summary>
    public TimeSpan? RemainingLock(string? email)
    {
        if (!_entries.TryGetValue(Key(email), out var entry) || entry.LockedUntil is not { } until)
        {
            return null;
        }

        var left = until - clock.GetUtcNow();
        return left > TimeSpan.Zero ? left : null;
    }

    public void RecordFailure(string? email)
    {
        var now = clock.GetUtcNow();
        if (_entries.Count >= MaxTrackedEmails)
        {
            Purge(now);
        }

        _entries.AddOrUpdate(
            Key(email),
            _ => new Entry(1, now, null),
            (_, old) => Next(old, now));
    }

    public void RecordSuccess(string? email) => _entries.TryRemove(Key(email), out _);

    private static Entry Next(Entry old, DateTimeOffset now)
    {
        var windowExpired = now - old.FirstFailure > FailureWindow;
        var lockExpired = old.LockedUntil is { } until && until <= now;
        if (windowExpired || lockExpired)
        {
            return new Entry(1, now, null);
        }

        var failures = old.Failures + 1;
        return new Entry(failures, old.FirstFailure, failures >= MaxFailures ? now + LockDuration : old.LockedUntil);
    }

    private void Purge(DateTimeOffset now)
    {
        foreach (var (key, entry) in _entries)
        {
            var finished = entry.LockedUntil is { } until ? until <= now : now - entry.FirstFailure > FailureWindow;
            if (finished)
            {
                _entries.TryRemove(key, out _);
            }
        }
    }

    private static string Key(string? email) => (email ?? string.Empty).Trim();
}
