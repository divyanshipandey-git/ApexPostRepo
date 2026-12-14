# Debugging log (Week 6, A4)

Three investigations, each reproduced in `tools/ApexPost.DebugLab` (a small console project that holds the defect next to its
fix; production code does not reference it). Regression tests: `tests/ApexPost.UnitTests/Application/DebugLabRegressionTests.cs`
(10 tests).

**What is already evidenced and what you still capture.** The command output below was produced by real runs on this
repository, including a real memory dump analysed with `dotnet-dump`. Investigations 1 and 2 are written so you can repeat them
in Visual Studio; the "Screenshot" lines say exactly what to capture into `docs/week6/` (a debugger screenshot cannot be
produced from the command line). **Dump files are never committed**: the dump used here was written to a temp folder and deleted.

---

## Investigation 1: a bug that only appears for certain data (conditional breakpoint / tracepoint)

**Symptom.** A courier uploads 101 scans; the server reports 100 stored. 100 or 99 scans work. Nothing throws.

```
> dotnet run --project tools/ApexPost.DebugLab -- batch 101
Input 101 scans -> 100 scans in 1 batch(es).
> dotnet run --project tools/ApexPost.DebugLab -- batch 100
Input 100 scans -> 100 scans in 1 batch(es).
```

**Hypothesis.** The batching code (100 per batch) loses the remainder when the count is not a multiple of 100.

**Tools / steps (Visual Studio).**
1. Open `tools/ApexPost.DebugLab/Scenarios.cs`, put a breakpoint inside the loop of `ScanBatching.SplitBuggy`.
2. Right-click the breakpoint, *Conditions*: `b == 0 && items.Count == 101` (conditional), or *Hit Count* `= 1`. Stopping 100 times for a normal batch would be useless.
3. Use a **tracepoint** (breakpoint with *Actions*: "Log a message", tick *Continue execution*): `batchCount={batchCount} items={items.Count}`.
4. Set the program arguments to `batch 101` (Project > Debug properties) and run.

**Evidence.** The console output above is real, and the Visual Studio run was captured too. With a conditional breakpoint `b == 0 && items.Count == 101` on the `batches.Add` line (`docs/week6/debugger/debug-1-conditional-breakpoint.png`) and a tracepoint (message `batchCount={batchCount} items={items.Count}`, *Continue execution* ticked) the Output window printed `batchCount=1 items=101` (`docs/week6/debugger/debug-1-tracepoint-output.png`): 101 scans give one batch, so the 101st scan has nowhere to go. A correct answer needs 2 batches. The program then exited with code 0, which is why the bug is silent.
The conditional breakpoint was set in the debugger only; `Scenarios.cs` was not edited for the capture.
Screenshots: `docs/week6/debugger/debug-1-conditional-breakpoint.png` (breakpoint settings dialog) and `docs/week6/debugger/debug-1-tracepoint-output.png` (Output window).

**Root cause.** `items.Count / BatchSize` is integer division: 101 / 100 = 1, so the loop never creates the partial last batch.

**Fix.** `(items.Count + BatchSize - 1) / BatchSize` (round up).

**Regression test.** `Split_keeps_every_scan_and_creates_a_final_partial_batch` (counts 0, 1, 100, 101, 200, 201; asserts no scan is lost) and
`The_original_defect_is_reproducible_for_101_scans`, which documents the old behaviour.

---

## Investigation 2: allocation problem (Diagnostic Tools, memory usage)

**Symptom.** Building a 20,000-line export takes seconds and the process memory jumps, although the output is only 620 KB.

```
> dotnet run --project tools/ApexPost.DebugLab -- report 20000
string +=:     20000 lines, 620,000 chars, 3737 ms, 11,827.1 MB allocated
> dotnet run --project tools/ApexPost.DebugLab -- report 20000 fixed
StringBuilder: 20000 lines, 620,000 chars,    1 ms,      2.4 MB allocated
```

**Hypothesis.** Something in the loop allocates a lot more than the result size, so the cost is in allocation, not in I/O.

**Tools / steps (Visual Studio).**
1. Run `report 20000` with *Debug > Performance Profiler > .NET Object Allocation* or the **Diagnostic Tools** window (*Debug > Windows > Show Diagnostic Tools*).
2. In the *Memory Usage* tab take a snapshot before and after the call (add a breakpoint after `BuildBuggy`), and open the second snapshot sorted by *Size*.
3. In the *CPU Usage* tab note `String.Concat` as the hot path.

**Evidence.** The program itself counted 11.8 GB allocated for 0.6 MB of text (about 19,000 times the output size) in 3.7 s (`GC.GetTotalAllocatedBytes`, console output above). In Visual Studio Diagnostic Tools the process-memory graph shows the garbage collector running continuously, and a snapshot taken after the loop with *Show dead objects* ticked lists `System.String` first: 21,720 objects, 7.29 MB of the 7.77 MB managed heap. A snapshot only sees what is still on the heap, so the 11.8 GB figure comes from the program's own counter, not from this screenshot. Part of those 21,720 strings are the 20,000 input tracking numbers.
Screenshot: `docs/week6/debugger/debug-2-diagnostic-tools.png` (memory snapshots, `System.String` on top).

**Root cause.** `text += line` in a loop creates a new string and copies everything so far on each iteration: O(n²) time and allocation.

**Fix.** One `StringBuilder` (pre-sized). Identical output, 2.4 MB, 1 ms.

**Regression test.** `Report_builder_output_is_identical_to_the_original_but_allocates_little` (same text; allocations < 2 MB for 3,000 lines).

---

## Investigation 3: memory dump analysis (leak)

**Symptom.** After 100,000 short "requests" the process holds 208.8 MB even after a full garbage collection, although nothing should be alive.

```
> dotnet run --project tools/ApexPost.DebugLab -- leak
Done. Live managed memory after full GC: 208.8 MB. PID 4112. ...
```

**Hypothesis.** Objects are still reachable from a root (a static field or handle), so the GC cannot free them.

**Tools.** `dotnet-dump collect -p <pid> --type Full` then `dotnet-dump analyze`.

```
> dotnet-dump collect -p 4112 -o leak.dmp --type Full        (303 MB; kept in a temp folder, deleted afterwards)
> dotnet-dump analyze leak.dmp
> dumpheap -stat
7ff85fc33868   100,000     4,000,000  ApexPost.DebugLab.ScanListener
7ff85fc3cd30   100,001     6,400,064  System.Action<System.String>
7ff85fb335f8   100,002   207,203,632  System.Byte[]
Total 412,919 objects, 225,875,476 bytes

> dumpheap -type ApexPost.DebugLab.ScanListener -short      (take one address)
> gcroot 01ea7f800028
HandleTable:
   -> System.Object[]
   -> System.Action<System.String>          (the multicast delegate behind the static event)
   -> System.Object[]                        (its invocation list)
   -> System.Action<System.String>          (handler bound to one listener)
   -> ApexPost.DebugLab.ScanListener
Found 1 unique roots.
```

**Evidence.** 100,000 `ScanListener` objects (each with a 2 KB payload, hence 207 MB of `byte[]`) are alive although every request is over.
`gcroot` shows the only root is the invocation list of the static event `ScanEvents.ScanReceived`.
Screenshot: `docs/week6/debugger/debug-3-dumpheap-stat.png` and `docs/week6/debugger/debug-3-gcroot.png` (terminal). In Visual Studio you can open the same `.dmp`
(*File > Open*, then *Debug Managed Memory*) and follow *Referenced By*; do not commit the file.

**Thread evidence (`clrthreads`, `clrstack`).** The first dump was deleted before this was captured, so the lab was run again, a new dump taken
(`dotnet-dump collect -p 20588 --type Full`, 321 MB, kept in a temp folder and deleted afterwards) and analysed; the output is in
`docs/week6/debugger/debug-3-clrstack.txt` (text only: no screenshot was taken of this second run, and PID and addresses differ from the first run, the counts are the same:
100,000 `ScanListener`, 100,001 `Action<String>`, 100,002 `byte[]`, 207,203,632 bytes).

* `clrthreads`: 3 managed threads (finalizer, main, timer), 0 dead, 0 unstarted. The process is not hung: the main thread is waiting on purpose (next line).
* `clrstack` on the main thread: `Program.<Main>` -> `Task.InternalWait` -> `Monitor.Wait`. It is only waiting for the lab's 2-minute `Task.Delay`
  (the pause that leaves time to take the dump). `clrstack` on the timer thread shows `TimerQueue.TimerThread` waiting.
* What this shows: the two stacks captured contain no application code except `Program.<Main>` waiting on the delay, and `gcroot` reports exactly one root, a **strong handle** (`HandleTable`), which is the static event's delegate. So the objects are kept alive by
  the heap (static event -> invocation list -> handler -> listener), not by a running thread. The finalizer thread's stack was not captured.

**Second capture: the running API (no leak, as a comparison).** The brief says "capture a dump of the running API", so the real `ApexPost.Api` was also started
(Development profile, local demo database), sent 30 authenticated `GET /api/v2/shipments` requests, and dumped (`dotnet-dump collect -p <pid> --type Full`, 296 MB, deleted afterwards).
Output: `docs/week6/debugger/debug-3-api-dump.txt`. Result: 14 managed threads, 0 dead; the main thread is in `Program.<Main>` waiting for `RunAsync`; the sampled worker
thread is idle; the whole heap is **23.4 MB in 249,762 objects**; there are no `ScanListener` objects. The largest type is `OpenTelemetry.Metrics.MetricPoint[]` (27 arrays, 3.9 MB),
which is the metrics aggregation buffer and is bounded by the number of metric streams, not by the number of requests. So the API has no leak and no hung thread; the lab
dump above is the one that shows a leak, found with the same commands. A second dump of the same API was then taken and **every** thread's stack was read (`clrthreads`, `clrstack -all`; `docs/week6/debugger/debug-3-api-all-threads.txt`): 15 managed threads, none running application code, six thread-pool workers parked in `LowLevelLifoSemaphore.Wait` (idle), the rest in their normal wait loops (timer, gate, Kestrel heartbeat, OpenTelemetry metric reader, IO poller, finalizer). No thread holds or waits on an application lock, so there is no deadlock or stuck request. The thread count differs from the 14 above only because the two dumps are separate runs of the process.

**Root cause.** Each listener subscribes to a static event in its constructor and never unsubscribes. The static event holds a strong reference to every handler, and so to every listener and its payload.

**Fix.** `ScanListener.Dispose()` unsubscribes (`ScanEvents.ScanReceived -= _handler`) and callers dispose it.
After the fix: `Live managed memory after full GC: 0.3 MB`.

**Regression tests.** `Disposed_listener_is_no_longer_reachable_from_the_static_event` and `Disposed_listener_can_be_garbage_collected` (a `WeakReference` to a disposed listener is dead after a GC).

---

## Rules followed

* No dump file is in the repository (`*.dmp` is in `.gitignore`; the dump of this log lived in a temp folder and was deleted).
* Only fictional data (`scan-0001`, `APX-00000001`).
* The lab's defective methods are named `*Buggy` and exist only to reproduce and document the defect; nothing in `src/` calls them.
