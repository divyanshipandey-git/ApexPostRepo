using System.Text;

namespace ApexPost.DebugLab;

/// <summary>Investigation 1: a defect that only shows for certain data (the 101st scan).</summary>
public static class ScanBatching
{
    public const int BatchSize = 100;

    /// <summary>DEFECT: integer division drops the last partial batch, so a 101st scan silently disappears.</summary>
    public static List<List<T>> SplitBuggy<T>(IReadOnlyList<T> items)
    {
        var batches = new List<List<T>>();
        var batchCount = items.Count / BatchSize;               // 101 / 100 = 1
        for (var b = 0; b < batchCount; b++)
        {
            batches.Add(items.Skip(b * BatchSize).Take(BatchSize).ToList());
        }
        return batches;
    }

    /// <summary>FIX: round the batch count up, so the remainder forms a final, smaller batch.</summary>
    public static List<List<T>> Split<T>(IReadOnlyList<T> items)
    {
        var batches = new List<List<T>>();
        var batchCount = (items.Count + BatchSize - 1) / BatchSize;
        for (var b = 0; b < batchCount; b++)
        {
            batches.Add(items.Skip(b * BatchSize).Take(BatchSize).ToList());
        }
        return batches;
    }
}

/// <summary>Investigation 2: an allocation problem visible in the Diagnostic Tools memory view.</summary>
public static class ReportBuilder
{
    /// <summary>DEFECT: <c>+=</c> on a string inside a loop copies the whole text every iteration (quadratic allocation).</summary>
    public static string BuildBuggy(IReadOnlyList<string> trackingNumbers)
    {
        var text = string.Empty;
        foreach (var number in trackingNumbers)
        {
            text += $"{number};Delivered;Depot-1\n";
        }
        return text;
    }

    /// <summary>FIX: one growing buffer.</summary>
    public static string Build(IReadOnlyList<string> trackingNumbers)
    {
        var text = new StringBuilder(trackingNumbers.Count * 28);
        foreach (var number in trackingNumbers)
        {
            text.Append(number).Append(";Delivered;Depot-1\n");
        }
        return text.ToString();
    }
}

/// <summary>Investigation 3: a leak that needs a memory dump to explain (a static event that is never unsubscribed).</summary>
public static class ScanEvents
{
    /// <summary>DEFECT when subscribers are not removed: this static event keeps every subscriber (and what it captured) alive.</summary>
    public static event Action<string>? ScanReceived;

    public static void Raise(string trackingNumber) => ScanReceived?.Invoke(trackingNumber);
}

/// <summary>Stands for a per-request object that listens for scans and holds a payload.</summary>
public sealed class ScanListener : IDisposable
{
    private readonly byte[] _payload = new byte[2048];
    private readonly Action<string> _handler;

    public int Seen { get; private set; }

    public ScanListener()
    {
        _handler = _ => Seen++;
        ScanEvents.ScanReceived += _handler;
        _payload[0] = 1;
    }

    /// <summary>FIX: unsubscribe, so the static event no longer roots this object.</summary>
    public void Dispose() => ScanEvents.ScanReceived -= _handler;
}
