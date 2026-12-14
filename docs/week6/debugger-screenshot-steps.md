# Visual Studio debugger screenshots: step by step

Three screenshots. Everything uses the small practice program `tools/ApexPost.DebugLab`.
Save every PNG in **`docs/week6/`** (the folder next to this file) with exactly the names below.

| # | File name | Which window to capture | Investigation |
|---|---|---|---|
| 1 | `debugger/debug-1-conditional-breakpoint.png` | the **Breakpoint Settings** panel with the condition typed in | 1 |
| 2 | `debugger/debug-1-tracepoint-output.png` | the **Output** window showing the tracepoint message | 1 |
| 3 | `debugger/debug-2-diagnostic-tools.png` | the **Diagnostic Tools** window with the memory snapshot (System.String on top) | 2 |

How to take a screenshot: press **Win + Shift + S**, drag a rectangle around the window, then paste into Paint
(**Win + V** or Ctrl + V) and **File > Save as > PNG** into `docs/week6/` with the name above. Capture the whole
Visual Studio window where it helps (breakpoint line, panel and code visible together).

Before you start: open `ApexPost.sln` in Visual Studio, in Solution Explorer open the `tools` folder and set
**ApexPost.DebugLab** as the startup project (right-click it, *Set as Startup Project*). Set the configuration to **Debug**.

---

## Investigation 1: conditional breakpoint and tracepoint (screenshots 1 and 2)

**A. Program arguments**
1. Right-click `ApexPost.DebugLab` > **Properties** (or Debug > *ApexPost.DebugLab Debug Properties*).
2. Open **Debug > General > Open debug launch profiles UI**, in *Command line arguments* type: `batch 101`. Close the window.

**B. Conditional breakpoint (screenshot 1)**
1. Open `tools/ApexPost.DebugLab/Scenarios.cs`. Go to **line 17**: `batches.Add(items.Skip(b * BatchSize).Take(BatchSize).ToList());`
   (inside `ScanBatching.SplitBuggy`).
2. Click in the grey margin left of line 17 to place a red breakpoint (or press **F9** on the line).
3. Right-click the red dot > **Conditions...** (or hover it and click the gear icon). A **Breakpoint Settings** panel opens.
4. Tick **Conditions**, leave *Conditional Expression* and *Is true*, and type: `b == 0 && items.Count == 101`
5. **Take screenshot 1 now:** the Breakpoint Settings panel with the condition visible and the code line behind it.
   Save as `docs/week6/debugger/debug-1-conditional-breakpoint.png`.
6. Press **F5**. The program stops on line 17 only because the condition is true. (Optional: a second screenshot of the stopped
   line is welcome but not required.) Press **Shift + F5** to stop debugging.

**C. Tracepoint (screenshot 2)**
1. Remove the condition: in the same panel untick **Conditions** (or delete the breakpoint and set a new one on line 17).
2. In the Breakpoint Settings panel tick **Actions**. In *Show a message in the Output Window* (or "Log a message") type exactly:
   `batchCount={batchCount} items={items.Count}`
3. Tick **Continue execution** (otherwise it stops instead of just logging). The red dot becomes a red diamond: that is a tracepoint.
4. Open the Output window: **View > Output**, and in the *Show output from* drop-down pick **Debug**.
5. Press **F5**. When the program ends, the Output window shows a line like `batchCount=1 items=101`.
6. **Take screenshot 2 now:** the Output window with that line visible (include the red diamond in the code if you can).
   Save as `docs/week6/debugger/debug-1-tracepoint-output.png`.

What the numbers mean (for the viva): 101 items / 100 per batch = 1 with integer division, so the loop creates one batch
and the 101st scan is lost. The fix is `(items.Count + BatchSize - 1) / BatchSize`.

---

## Investigation 2: Diagnostic Tools, memory (screenshots 3 and 4)

1. Change the arguments (same dialog as step A above) to: `report 20000`
2. Open `tools/ApexPost.DebugLab/Program.cs`. Put a breakpoint on **line 23** (`sw.Stop();`, right after `BuildBuggy` has finished).
3. Press **F5**. The Diagnostic Tools window opens by itself on the right. If it does not: **Debug > Windows > Show Diagnostic Tools**.
4. In Diagnostic Tools click the **Memory Usage** tab, then **Take Snapshot** (a camera icon) once **before** the loop runs:
   do this at first only if the program stopped earlier; if it already stopped on line 23, just take the snapshot there.
   If the Memory Usage tab shows "heap profiling is disabled", click **Heap Profiling** and restart debugging with F5.
5. The program stops on line 23. Click **Take Snapshot** again. A row appears with object counts and heap size.
6. Click the **Objects** number (blue link) of the newest snapshot. A table opens. Sort by **Size** (click the column header):
   `System.String` should be on top with a very large size.
7. **Take screenshot 3 now:** the whole Visual Studio window with the Diagnostic Tools pane (timeline and snapshots) visible.
   If the snapshot table is open in the main area, include it. Save as `docs/week6/debugger/debug-2-diagnostic-tools.png`.
9. Press **Shift + F5** to stop.

---

## Check before you hand the images over
* The images are in `docs/week6/` and named exactly as in the table.
* No personal information is visible: close other windows, hide your Windows user name and any e-mail address in the title bar
  or file paths if they appear (crop the image, or blur it in Paint).
* No token, password or connection string is visible (none is used by this practice program).

When the files are in place, tell me. I will look at each image, fix the "expected" wording in `DEBUGGING-LOG.md` to match what
the screenshots actually show, commit the PNGs on a new branch and open the PR.
