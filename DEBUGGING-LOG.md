# DEBUGGING-LOG.md - three investigations (Week 6, A4)

Each investigation follows the same steps: **symptom, hypothesis, tools, evidence, root cause, fix, regression test**.
Screenshots and command output are in `docs/week6/a4-*.png` and `docs/week6/a4-*.txt`. Values marked **(to fill)** are filled in
from the sessions on the lab VM.

| # | Technique | Problem | Where the problem lives |
|---|---|---|---|
| 1 | Conditional breakpoint + tracepoint | A courier can read another courier's scans (IDOR), **only for scans that belong to someone else** | **Real bug** in the Week 5 code (`week6-baseline`), found by Burp (B-07), fixed in `1ab8b8a` |
| 2 | Visual Studio Diagnostic Tools (CPU Usage, memory graph, .NET Object Allocation Tracking) | Manifest export slow and memory-hungry | **Reproduced on purpose** on `week6-debug-demo` (planted `2e7148a`, fixed `50af4a4`) |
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

**Symptom.** The manifest export (`GET /api/v2/demo/manifest.csv`, about 4 000 lines) takes about **(to fill)** s per call, the
API's memory graph jumps on every call, and other requests slow down while it runs.

**Hypothesis.** The export is not slow because of SQL (one query, a few rows) but because of how the CSV text is built: if every
line is added with `string +=`, each line copies the whole text so far. That would show up as time in `String.Concat` /
`Buffer.Memmove` and as gigabytes of short-lived strings (many garbage collections), not as objects that stay alive.

**Tools.** Visual Studio **Diagnostic Tools** window (Process Memory graph with its GC markers, **CPU Usage** > Record CPU
Profile, Top Functions / Hot Path) and **Debug > Performance Profiler > .NET Object Allocation Tracking** for the allocated bytes.
A Memory Usage *snapshot* alone would not show this problem: snapshots list live objects, and these strings are already garbage
when the snapshot forces a collection. That difference is itself a finding.

**Steps.**

1. `git checkout 2e7148a` (planted state of `week6-debug-demo`), open the solution, F5 on `ApexPost.Api`.
2. **Debug > Windows > Show Diagnostic Tools** (Ctrl+Alt+F2). In **CPU Usage**, click **Record CPU Profile**.
3. In PowerShell: `powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario export -Requests 5`
   (prints status, size, seconds and the API's working set per export).
4. Stop the recording. **Top Functions** / **Hot Path**: `ApexPost.Api.DebugDemo.ManifestCsv.Build` -> `String.Concat`.
   Screenshots **`a4-2-cpu-hot-path.png`** and **`a4-2-memory-graph.png`** (the Process Memory saw-tooth with GC markers).
5. Stop debugging. **Debug > Performance Profiler** (Alt+F2) > tick **.NET Object Allocation Tracking** > Start, run step 3 with
   `-Requests 3`, Stop collection. **Allocations** tab: `System.String` with the largest bytes; its **Call tree** leads to
   `ManifestCsv.Build`. Screenshot **`a4-2-allocations-before.png`**.
6. `git checkout 50af4a4` (fixed), repeat steps 3-5. Screenshots **`a4-2-allocations-after.png`**, **`a4-2-cpu-after.png`**.

**Evidence.**

| Measure | Before (`2e7148a`) | After (`50af4a4`) |
|---|---|---|
| Seconds per export (`debug-load.ps1`) | (to fill) | (to fill) |
| `System.String` bytes allocated for 3 exports (allocation tracking) | (to fill) | (to fill) |
| Top function in the CPU profile | (to fill: `String.Concat` expected) | (to fill) |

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

**Symptom.** After a few thousand shipment lookups (`GET /api/v2/demo/lookup/APX-10000004`) the API's working set has grown by
about **(to fill)** MB and does not go down when the traffic stops, not even after a garbage collection.

**Hypothesis.** Something keeps a reference to per-request data. If so, a heap dump will show many objects of one type that a GC
cannot free, and `gcroot` on one of them will name the reference that keeps them alive.

**Tools.** `dotnet-dump collect` (heap dump of the running API) and `dotnet-dump analyze` with `dumpheap -stat`,
`dumpheap -type ... -stat`, `gcroot` and `clrthreads`, through `scripts/capture-dump.ps1` (on `week6-debug-demo`). Optionally the
same dump in Visual Studio (File > Open > File, "Debug with Managed Only": threads and stacks; the managed-heap view needs
Visual Studio Enterprise).

**Steps.**

1. `git checkout 2e7148a`, start the API **without** the debugger:
   `powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1 -NoWeb`.
2. `powershell -ExecutionPolicy Bypass -File .\scripts\debug-load.ps1 -Scenario leak` - 2 000 lookups in batches of 250; after
   each batch it prints the API's own count of kept snapshots and the API's working set. Screenshot **`a4-3-load-before.png`**.
3. `powershell -ExecutionPolicy Bypass -File .\scripts\capture-dump.ps1 -Label before` - collects a heap dump into `%TEMP%`, runs
   the analysis, writes **`docs/week6/a4-3-dump-analysis-before.txt`** and deletes the dump.
4. Read the text: in `dumpheap -stat` the biggest entries are `System.Byte[]` and
   `ApexPost.Api.DebugDemo.LookupSnapshot` (one per lookup); `gcroot` on one snapshot ends in the **static field** of
   `LookupSnapshots` (a `List<LookupSnapshot>`), which lives as long as the process.
5. `week6-run.ps1 -Stop`, `git checkout 9cfe74c` (fixed), repeat steps 1-3 with `-Label after`:
   **`a4-3-load-after.png`**, **`docs/week6/a4-3-dump-analysis-after.txt`**.

**Evidence.**

| Measure | Before (`2e7148a`) | After (`9cfe74c`) |
|---|---|---|
| Snapshots kept after 2 000 lookups (API answer) | (to fill: 2 000+ expected) | (to fill: 100 expected) |
| API working set after 2 000 lookups | (to fill) MB | (to fill) MB |
| `LookupSnapshot` objects in the dump (`dumpheap -type ... -stat`) | (to fill) | (to fill) |
| `gcroot` path | (to fill: static `List<LookupSnapshot>` expected) | (to fill) |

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
  handlers that are never removed, and caches without a limit.
