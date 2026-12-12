# DEBUG-DEMO.md - Week 6 (A4) debugging demonstrations

> **DO NOT MERGE THIS BRANCH.** `week6-debug-demo` adds two Admin-only endpoints (hidden from OpenAPI) with problems planted on
> purpose, so they can be found with Visual Studio's Diagnostic Tools and a memory dump (the lab allows reproducing them):
>
> * `GET /api/v2/demo/manifest.csv?lines=4000` - builds a CSV with `+=` in a loop (quadratic copying, Large Object Heap churn).
>   Investigation 2. Fixed in the next commit with a `StringBuilder` and an allocation-budget test.
> * `GET /api/v2/demo/lookup/APX-10000004` - keeps a 32 KB "snapshot" of every lookup in a static list (a leak).
>   Investigation 3. Fixed in the commit after that with a bounded buffer and a test.
>
> Investigation 1 (conditional breakpoint) uses the **real** IDOR bug on `week6-baseline`; no planted code is needed for it.
> The full write-up, the steps and the evidence are in `DEBUGGING-LOG.md` on `week6-security-admin`.

Tools on this branch: `scripts\debug-load.ps1 -Scenario export|leak` (load), `scripts\capture-dump.ps1` (dotnet-dump collect +
analyze; the dump stays in %TEMP% and is deleted, only the text output is kept).
