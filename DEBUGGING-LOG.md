# DEBUGGING-LOG.md - three investigations (Week 6, A4)

Each investigation follows the same steps: **symptom, hypothesis, tools, evidence, root cause, fix, regression test**.
Screenshots and command output are in `docs/week6/a4-*.png` and `docs/week6/a4-*.txt`, from the sessions on the lab VM on
14 and 15 December 2026.

| # | Technique | Problem | Where the problem lives |
|---|---|---|---|
| 1 | Conditional breakpoint + tracepoint | A courier can read another courier's scans (IDOR), **only for scans that belong to someone else** | **Real bug** in the Week 5 code (`week6-baseline`), found by Burp (B-07), fixed in `1ab8b8a` |
| 2 | Visual Studio Diagnostic Tools and Performance Profiler (CPU Usage, .NET Object Allocation Tracking) | Manifest export slow and memory-hungry | **Reproduced on purpose** on `week6-debug-demo` (planted `2e7148a`, fixed `50af4a4`) |
| 3 | Memory dump (`dotnet-dump collect` / `analyze`) | API memory grows with every lookup and never comes back | **Reproduced on purpose** on `week6-debug-demo` (planted `2e7148a`, fixed `9cfe74c`), as the lab allows ("a static cache that never shrinks") |

`week6-debug-demo` is **never merged**: its two endpoints are Admin-only, hidden from OpenAPI and exist only for these sessions.
**No dump file is committed** (`*.dmp` is in `.gitignore`, and `scripts/capture-dump.ps1` writes the dump to `%TEMP%` and deletes
it): a dump contains the process memory, secrets included. Only the text output of `dotnet-dump analyze` is kept.

---

## Investigation 1 - conditional breakpoint and tracepoint (a bug that appears only for certain data)

**Symptom.** In Burp (B-07), courier008 called `GET /api/v2/shipments/APX-10000004/scans` and got scans that courier-007 had
recorded, including recipients' signature names. A courier must only see their own scans. Most calls looked fine; the wrong rows
appeared only when a shipment had scans of **another** courier.

**Hypothesis.** The list action returns the whole history and nothing compares `scan.CourierId` with the caller's `courierId`
claim. If that is right, a breakpoint that stops only when *the scan's courier differs from the caller's courier* will hit on the
Week 5 code and never on the fixed code.

**Tools.** Visual Studio debugger: a breakpoint on a lambda, a **conditional expression**, then the same breakpoint as a
**tracepoint** (an Output-window message that does not stop the program). The calls were sent from PowerShell with
`Invoke-RestMethod` as courier008, so they are easy to repeat. Run on the lab VM on 2026-12-14 (17:40-22:28).

**Steps (as run).**

1. `git checkout week6-baseline`, open `ApexPost.slnx`, start-up project `ApexPost.Api`, profile `https`.
2. `ApexPost.Api/Controllers/V2/ScansV2Controller.cs`, action `List` (line 61):
   `Ok((await parcels.ScansAsync(trackingNumber, cancellationToken)).Select(scan => scan.ToResponseV2()).ToList());`
   Cursor inside `ToResponseV2`, F9: only `scan.ToResponseV2()` is highlighted (location *Line 61, Character 89*), so the
   breakpoint is checked once per scan. With the cursor at the start of the line, F9 put it on the whole statement
   (*Character 9*), where `scan` does not exist.
3. Right-click the breakpoint > **Conditions** > Conditional Expression, *Is true*: `scan.CourierId != "courier-008"`, and the call
   is made **as courier008**: the program stops only when a scan of **another** courier is about to be returned.
   *First try, which did not work:* `User.IsInRole("Courier") && scan.CourierId != User.FindFirst("courierId").Value`. The
   breakpoint is in the lambda's frame (the Call Stack shows `ScansV2Controller.List.AnonymousMethod__3_0`). The lambda captures
   nothing, so the compiler makes it a method of a cached helper class, not of the controller, and the controller's `User` is not
   in scope there. A condition can only use what the stopped frame can see.
4. F5, then as courier008 in PowerShell:

   ```powershell
   $pw = ((dotnet user-secrets list --project ApexPost.Api) | Select-String 'Auth:DemoPassword = (.+)').Matches[0].Groups[1].Value
   $t8 = (Invoke-RestMethod -Method Post -Uri https://localhost:7241/api/v2/auth/token -ContentType 'application/json' `
          -Body (@{ userName = 'courier008'; password = $pw } | ConvertTo-Json)).accessToken
   Invoke-RestMethod -Uri https://localhost:7241/api/v2/shipments/APX-10000004/scans -Headers @{ Authorization = "Bearer $t8" } |
       Format-Table scanId, courierId, location
   ```

   The debugger stops on the first scan. Locals: `scan.CourierId = "courier-007"`, `Location = "Northvale depot"`,
   `Notes = "Picked up at the counter"`; the Breakpoints window shows the condition.
   Screenshots **`a4-1-conditional-breakpoint.png`**, **`a4-1-breakpoint-condition.png`**.
5. Turned into a **tracepoint**: the condition stays, **Actions** > "Show a message in the Output Window":
   `IDOR? scan {scan.ScanId} of {scan.CourierId} returned to courier008`, **Continue code execution** ticked.
   *Mistake on the way:* the message was first pasted into the **condition** box. On the next call Visual Studio stopped with
   "The condition for a breakpoint failed to execute ... error CS1003: Syntax error, ':' expected": a condition that cannot be
   evaluated is reported and stops the program, it is never skipped silently. Moved to the Actions box, it worked.
6. `git checkout week6-security-admin`, all breakpoints deleted, the same tracepoint on the fixed code (line 64,
   `.Select(scan => scan.ToResponseV2())`, which now comes after `.Where(scan => User.MayReadScansOf(scan.CourierId))`),
   the same call as courier008. Screenshots **`a4-1-after-no-hit.png`**, **`a4-1-after-courier008-empty.png`**.

**Evidence.**

| | Old code (`week6-baseline`) | Fixed code (`week6-security-admin`) |
|---|---|---|
| Courier008's call returns | **5 scans, all of courier-007** (`a4-1-courier008-sees-007.png`) | **nothing** (`a4-1-after-courier008-empty.png`) |
| Conditional breakpoint | stopped on the first scan, `CourierId = "courier-007"` | - |
| Tracepoint lines in Output | one per foreign scan, the program never stopped: 3 for the rest of the stopped call + 5 for the next call (`a4-1-tracepoint-output.png`) | **0**: searching the Output for `IDOR` gives "The following specified text was not found" (`a4-1-after-no-hit.png`) |

**Root cause.** Authorization on the scan list was by **role only** (`[Authorize(Roles = CourierOrAdmin)]`). The upload had an
ownership rule (`MayUploadFor`: a courier uploads only under their own `courierId`), but reading had none, so any courier could read
any shipment's scan history by changing the tracking number in the URL - an insecure direct object reference.

**Fix.** `1ab8b8a`: `ClaimsPrincipalExtensions.MayReadScansOf(courierId)` (Admin: everything; Courier: only their own
`courierId`), applied in the v2 and v1 list actions with `.Where(scan => User.MayReadScansOf(scan.CourierId))`.

**Regression test.** `ApexPost.Api.IntegrationTests/ScanAuthorizationTests.cs` (3 tests on a real database): courier007 uploads a
scan; courier008 does **not** see it; courier007 does; the admin sees the whole history. Automatic re-test: B-07 in
`scripts/security-smoke.ps1`.

---

## Investigation 2 - Visual Studio Diagnostic Tools (a large allocation in a loop)

**Symptom.** The manifest export (`GET /api/v2/demo/manifest.csv?lines=4000`, a 184,712-byte CSV of 4,001 lines) took
**0.74-2.16 s** per call under the debugger, and the API's working set went from about **100 MB to ~265 MB** during 5 exports
(`debug-load.ps1`, 2026-12-14 22:52). With the allocation profiler attached one export took **4-5.4 s**.

**Hypothesis.** The export is not slow because of SQL (one query, a few dozen rows) but because of how the CSV text is built: if
every line is added with `string +=`, each line copies the whole text so far. That would show up as gigabytes of short-lived
strings, most of them on the Large Object Heap (LOH), and as many gen 2 collections - not as objects that stay alive.

**Tools.** Visual Studio **Diagnostic Tools** while debugging (Process Memory and CPU graphs, CPU Usage > Record CPU Profile) and
**Debug > Performance Profiler** with **.NET Object Allocation Tracking** (Insights, Allocations by heap, Collections) and
**CPU Usage**.

**Steps (as run, 2026-12-14 22:36 to 2026-12-15 00:20).**

1. `git checkout 2e7148a` (planted state), F5 on `ApexPost.Api`, Diagnostic Tools > CPU Usage > **Record CPU Profile**, then
   `powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario export -Requests 5`. In this Visual Studio version
   the CPU table appears only while the program is paused (Break All) and after a time range is selected on the graph, and the
   memory graph (private bytes, ~100 MB) hardly moved because the GC freed the strings quickly. The Performance Profiler shows the
   same data as one report, so the rest of the session used it.
2. **Debug > Performance Profiler** (Alt+F2) > **.NET Object Allocation Tracking** > Start, `debug-load.ps1 -Scenario export
   -Requests 3`, Stop collection. Report: **Insights**, **Allocations** (filter `String`, grouped by heap), **Collections** (sorted
   by Generation). Screenshots **`a4-2-insight-loh.png`**, **`a4-2-collections-before.png`**.
3. `git checkout 50af4a4` (fixed), the same 3 exports with **CPU Usage** (**`a4-2-cpu-after.png`**) and with allocation tracking
   (**`a4-2-insight-after.png`**, **`a4-2-allocations-after.png`**, **`a4-2-collections-after.png`**).

**Evidence.**

| Measure | Before (`2e7148a`) | After (`50af4a4`) |
|---|---|---|
| Output | 184,712 bytes, 4,001 lines | the same 184,712 bytes |
| Seconds per export, allocation profiler attached (3 exports) | 5.42 / 3.97 / 3.96 | 1.00 / 0.62 / **0.05** |
| Seconds per export, CPU profiler attached (3 exports) | - | 0.30 / 0.16 / **0.03** |
| Seconds per export, debugger attached (5 exports) | 2.16, then 0.74-0.86 | - |
| Visual Studio insight | **"Excessive LOH triggered gen2"** | CPU report: "No insights found" |
| `System.String` on the Large Object Heap (3 exports) | **9,222 allocations, 2,095,458,450 bytes (~2 GB)** | not used, see the note below |
| Gen 2 collections | **12 and more, all "AllocLarge"**, each pausing the whole app for 42-299 ms | 2 (GC #5 and #6, "AllocLarge", LOH 3.27 / 6.44 MiB): the same two as at the start of the before run, i.e. start-up, not the export |

The numbers add up: the text passes 85,000 bytes (42,500 UTF-16 characters, about line 920), so the other ~3,080 lines of each
export copy a growing string of 85-369 KB on the LOH: 3 x ~3,080 = ~9,240 allocations, average ~227 KB = ~2.1 GB.

*Note on the after allocation report.* Stop collection did not finish and the API was ended from Task Manager. That report holds
only the start-up part (no activity in the Object delta graph during the exports; 6 collections, all at start-up), so its LOH
numbers are not used. The after side rests on the time per export, the CPU report without the LOH insight, and the unit test below.

**Root cause.** `ManifestCsv.Build` did `csv += date + "," + ... + "\r\n"` for every line. Strings are immutable, so each line
allocates a new string as long as the whole text: for n lines about n x n / 2 characters are copied (for 4 500 lines of 45
characters that is roughly 0.9 GB per export), and once the text passes 85 000 bytes every copy is a Large Object Heap
allocation, which only a full (gen 2) collection frees.

**Fix.** `50af4a4`: one `StringBuilder`, sized up front (`(rows x days + 1) x 48` characters), with `Append` for each part; the
text is copied about once.

**Regression test.** `ApexPost.UnitTests/DebugDemo/ManifestCsvTests.cs` (on `week6-debug-demo`): the content is right (4 501
lines, first and last line) and one 4 500-line export allocates **less than 8 MB**
(`GC.GetAllocatedBytesForCurrentThread()` around the call, after a warm-up). The `+=` version would fail it by two orders of
magnitude.

---

## Investigation 3 - memory dump analysis (a leak)

**Symptom.** 2,000 shipment lookups (`GET /api/v2/demo/lookup/APX-10000004`, `debug-load.ps1 -Scenario leak`, 2026-12-15
00:25): after every batch of 250 the API's own count of kept snapshots grew (251, 502, 753 ... **2,008**) and its working set went
from **171 MB to 269 MB**. It never went down.

**Hypothesis.** Something keeps a reference to per-request data. If so, a heap dump will show many objects of one type that a GC
cannot free, and `gcroot` on one of them will name the reference that keeps them alive.

**Tools.** `dotnet-dump` 10.0.750501 (installed as a global tool by the script): `collect --type Heap`, then `analyze` with
`dumpheap -stat`, `dumpheap -type ... -stat` (also with `-live` and `-dead`), `gcroot` and `clrthreads`, through
`scripts/capture-dump.ps1` on `week6-debug-demo`.

**Steps (as run, 2026-12-15 00:22-00:37).**

1. `git checkout 2e7148a`, API **without** the debugger: `powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -NoWeb`.
2. `powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario leak`.
3. `powershell -ExecutionPolicy Bypass -File .\scripts\capture-dump.ps1 -Label before`: dump to `%TEMP%`, analysis to
   **`docs/week6/a4-3-dump-analysis-before.txt`**, dump deleted. **`a4-3-dump-stat-before.png`** shows the file.
4. `week6-run.ps1 -Stop`, `git checkout 9cfe74c` (fixed), steps 1-3 with `-Label after`: **`a4-3-load-after.png`**,
   **`docs/week6/a4-3-dump-analysis-after.txt`**.
5. The after dump still listed 869 snapshots, so one more dump of the same process was read with `-live` and `-dead`:
   **`docs/week6/a4-3-dump-live-dead-after.txt`** (dump deleted).

**Evidence.**

| Measure | Before (`2e7148a`) | After (`9cfe74c`) |
|---|---|---|
| Snapshots kept after 2,000 lookups (API answer) | **2,008**, rising with every batch | **100** after every batch |
| API working set during the 2,000 lookups | 171 -> **269 MB** | 169 -> 239 MB |
| `LookupSnapshot` objects in the dump | **2,008**, held by one `List<LookupSnapshot>` (3 backing arrays, 24,648 bytes) | 869 on the heap: **100 live** (`-live`) in one `Queue<LookupSnapshot>` (a 100-slot array, 824 bytes) and **769 dead** (`-dead`), unreachable and waiting for the next GC |
| `System.Byte[]` (the 32 KB payloads and everything else) | 9,579 objects, **69.7 MB** | 8,122 objects, 32.6 MB (including the 769 dead payloads not collected yet) |
| Managed heap total (`dumpheap -stat`) | 102.9 MB | 65.3 MB |
| `gcroot` of one snapshot | `Object[]` (the runtime's array of static fields) -> **`List<LookupSnapshot>` (static variable)** -> `LookupSnapshot[]` -> `LookupSnapshot`; "Found 1 unique roots" | the same chain through the `Queue<LookupSnapshot>`: still held by a static, but never more than 100 |

Reading notes: the working set is a coarse measure (the GC keeps freed memory for later instead of giving it back to Windows at
once), so the dump is the real evidence. `gcroot` printed `System.Action<...>.__HandledExceptionCallback` as the name of the static
variable; that name is not in our code. The static that holds the list is `LookupSnapshots.Snapshots`
(`private static readonly List<LookupSnapshot> Snapshots`), and the chain of types is what proves it.

**Root cause.** `LookupSnapshots` kept a 32 KB `LookupSnapshot` for every lookup in a `static List`. A static field is a GC root
for the whole life of the process and nothing ever removed an entry, so every snapshot stayed reachable: about 64 MB per 2 000
lookups that the GC could never free.

**Fix.** `9cfe74c`: a bounded buffer - `Queue<LookupSnapshot>` with `Capacity = 100`; adding the 101st drops the oldest, which
becomes garbage. Rule for the codebase: a cache must have a size limit or an expiry (or use `IMemoryCache` with `SizeLimit`).

**Regression test.** `ApexPost.UnitTests/DebugDemo/LookupSnapshotsTests.cs` (on `week6-debug-demo`): 2 000 adds leave exactly
`Capacity` (100) snapshots.

---

## What I would check first next time

* Data-dependent bug: a **conditional breakpoint or tracepoint** before adding log lines - it needs no code change or restart.
* "Slow and memory-hungry": the **CPU profile and the allocation view**, not a memory snapshot (garbage does not appear in it).
* "Memory only grows": a **dump**, `dumpheap -stat` for the type, `gcroot` for the reason - then look for statics, event
  handlers that are never removed, and caches without a limit. `dumpheap` also counts garbage that no GC has collected yet:
  `-live` / `-dead` separate the two.
* A breakpoint condition can only use what the stopped frame can see (in a lambda, not the controller's `User`); a condition that
  cannot be evaluated stops the program with an error message.
* Let the profiler finish its report: ending the profiled process from Task Manager loses the last events.
