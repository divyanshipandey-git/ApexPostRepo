namespace ApexPost.Branch.Models;

public enum BagEntryState
{
    Accepted,
    Duplicate,
    Unknown,
    OverLimit,
}

/// <summary>One scan in a dispatch bag, accepted or rejected, with the reason shown to the user.</summary>
public sealed record BagEntry(string TrackingNumber, DateTimeOffset ScannedAtUtc, BagEntryState State, string Reason)
{
    public bool IsAccepted => State == BagEntryState.Accepted;
}

/// <summary>
/// A dispatch bag: the shipments scanned into it, the scans that were rejected, and when it was started and closed.
/// This whole object is passed from the dispatch bag page to the bag summary page (ShellNavigationQueryParameters).
/// </summary>
public sealed class DispatchBag
{
    private readonly List<BagEntry> _accepted = [];
    private readonly List<BagEntry> _rejected = [];

    public DispatchBag(int limit)
    {
        Limit = limit;
        StartedAtUtc = DateTimeOffset.UtcNow;
    }

    public int Limit { get; }

    public DateTimeOffset StartedAtUtc { get; }

    public DateTimeOffset? ClosedAtUtc { get; private set; }

    public IReadOnlyList<BagEntry> Items => _accepted;

    public IReadOnlyList<BagEntry> Rejected => _rejected;

    public int Count => _accepted.Count;

    public bool IsFull => _accepted.Count >= Limit;

    public int DuplicateCount => _rejected.Count(entry => entry.State == BagEntryState.Duplicate);

    public int UnknownCount => _rejected.Count(entry => entry.State == BagEntryState.Unknown);

    public TimeSpan Duration => (ClosedAtUtc ?? DateTimeOffset.UtcNow) - StartedAtUtc;

    public bool Contains(string trackingNumber) =>
        _accepted.Any(entry => string.Equals(entry.TrackingNumber, trackingNumber, StringComparison.OrdinalIgnoreCase));

    public BagEntry Accept(string trackingNumber)
    {
        var entry = new BagEntry(trackingNumber, DateTimeOffset.UtcNow, BagEntryState.Accepted, "Added to the bag");
        _accepted.Add(entry);
        return entry;
    }

    public BagEntry Reject(string trackingNumber, BagEntryState state, string reason)
    {
        var entry = new BagEntry(trackingNumber, DateTimeOffset.UtcNow, state, reason);
        _rejected.Add(entry);
        return entry;
    }

    public void Close() => ClosedAtUtc = DateTimeOffset.UtcNow;
}
