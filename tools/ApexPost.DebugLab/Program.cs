using ApexPost.DebugLab;

// Usage:
//   dotnet run --project tools/ApexPost.DebugLab -- batch [count]      investigation 1
//   dotnet run --project tools/ApexPost.DebugLab -- report [count]     investigation 2 (add "fixed" to use the fix)
//   dotnet run --project tools/ApexPost.DebugLab -- leak [fixed]       investigation 3 (waits so a dump can be taken)
switch (args.FirstOrDefault())
{
    case "batch":
        var count = args.Length > 1 ? int.Parse(args[1]) : 101;
        var scans = Enumerable.Range(1, count).Select(i => $"scan-{i:D4}").ToList();
        var batches = ScanBatching.SplitBuggy(scans);
        Console.WriteLine($"Input {scans.Count} scans -> {batches.Sum(b => b.Count)} scans in {batches.Count} batch(es).");
        break;

    case "report":
        var n = args.Length > 1 ? int.Parse(args[1]) : 20000;
        var numbers = Enumerable.Range(1, n).Select(i => $"APX-{i:D8}").ToList();
        var useFix = args.Contains("fixed");
        var before = GC.GetTotalAllocatedBytes(true);
        var sw = System.Diagnostics.Stopwatch.StartNew();
        var text = useFix ? ReportBuilder.Build(numbers) : ReportBuilder.BuildBuggy(numbers);
        sw.Stop();
        var allocated = GC.GetTotalAllocatedBytes(true) - before;
        Console.WriteLine($"{(useFix ? "StringBuilder" : "string +=")}: {n} lines, {text.Length:N0} chars, {sw.ElapsedMilliseconds} ms, {allocated / 1024.0 / 1024.0:N1} MB allocated");
        break;

    case "leak":
        var fixedLeak = args.Contains("fixed");
        var kept = new List<ScanListener>();
        for (var i = 0; i < 100_000; i++)
        {
            var listener = new ScanListener();       // one per "request"
            if (fixedLeak) listener.Dispose();       // the fix: unsubscribe when the request ends
            // the request is over: the local goes out of scope, nothing else references the listener
        }
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        Console.WriteLine($"Done. Live managed memory after full GC: {GC.GetTotalMemory(true) / 1024.0 / 1024.0:N1} MB. PID {Environment.ProcessId}. Take the dump now; the process exits by itself after 2 minutes.");
        GC.KeepAlive(kept);
        await Task.Delay(TimeSpan.FromMinutes(2));
        break;

    default:
        Console.WriteLine("Usage: batch [count] | report [count] [fixed] | leak [fixed]");
        break;
}
