using ApexPost.DebugLab;
using Xunit;

namespace ApexPost.UnitTests.Application;

/// <summary>Regression tests for the three investigations in DEBUGGING-LOG.md.</summary>
public class DebugLabRegressionTests
{
    // ---- Investigation 1: the 101st scan was dropped -------------------------------------------------------

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(100, 1)]
    [InlineData(101, 2)]
    [InlineData(200, 2)]
    [InlineData(201, 3)]
    public void Split_keeps_every_scan_and_creates_a_final_partial_batch(int count, int expectedBatches)
    {
        var scans = Enumerable.Range(1, count).ToList();

        var batches = ScanBatching.Split(scans);

        Assert.Equal(expectedBatches, batches.Count);
        Assert.Equal(scans, batches.SelectMany(b => b).ToList());
        Assert.All(batches, b => Assert.InRange(b.Count, 1, ScanBatching.BatchSize));
    }

    [Fact]
    public void The_original_defect_is_reproducible_for_101_scans()
    {
        // Documents WHY the test above exists: the buggy version loses the 101st scan.
        var scans = Enumerable.Range(1, 101).ToList();
        Assert.Equal(100, ScanBatching.SplitBuggy(scans).Sum(b => b.Count));
    }

    // ---- Investigation 2: quadratic string allocation -----------------------------------------------------

    [Fact]
    public void Report_builder_output_is_identical_to_the_original_but_allocates_little()
    {
        var numbers = Enumerable.Range(1, 3000).Select(i => $"APX-{i:D8}").ToList();
        Assert.Equal(ReportBuilder.BuildBuggy(numbers), ReportBuilder.Build(numbers));

        var before = GC.GetAllocatedBytesForCurrentThread();
        _ = ReportBuilder.Build(numbers);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        // 3000 lines are about 93 KB of text; the string += version allocates several hundred MB for the same input.
        Assert.True(allocated < 2_000_000, $"Allocated {allocated:N0} bytes");
    }

    // ---- Investigation 3: static event kept every listener alive ------------------------------------------

    [Fact]
    public void Disposed_listener_is_no_longer_reachable_from_the_static_event()
    {
        var listener = new ScanListener();
        ScanEvents.Raise("APX-00000001");
        Assert.Equal(1, listener.Seen);

        listener.Dispose();
        ScanEvents.Raise("APX-00000002");

        Assert.Equal(1, listener.Seen); // no longer called: the event does not root it any more
    }

    [Fact]
    public void Disposed_listener_can_be_garbage_collected()
    {
        static WeakReference Create()
        {
            var l = new ScanListener();
            l.Dispose();
            return new WeakReference(l);
        }

        var weak = Create();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(weak.IsAlive);
    }
}
