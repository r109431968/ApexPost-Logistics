# QUALITY-REPORT.md - SonarQube code quality and quality gate (Week 6, A1)

> Every number below comes from the files `scripts/sonar-scan.ps1` wrote for each scan: `docs/week6/sonar/<scan>/summary.md`
> (+ `measures.json`, `issues.json`, `hotspots.json`, `quality-gate.json`, and for `final` `coverage-by-file.json`).
> Screenshots: `docs/week6/a1-*.png`.

## 1. Set-up

* SonarQube Community Build **26.11.0.134175** (MQR mode) in Docker, `http://localhost:9000`, project key `ApexPost-Logistics` (container `week6-sonarqube`). New code definition: **Previous version**.
* Scanner: `dotnet-sonarscanner` (global tool). Analysis of `ApexPost.slnx` (every project except the MAUI app, which is not in the
  solution and not part of this submission).
* Coverage: **coverlet** (`coverlet.collector` in every test project, `coverlet.runsettings`, **OpenCover** format), imported with
  `sonar.cs.opencover.reportsPaths=TestResults/**/coverage.opencover.xml`. The whole Week 5 suite runs (unit, integration on LocalDB,
  BDD).
* Not analysed: generated code (`**/Generated/**` - the NSwag client), EF migrations (`**/Migrations/**`), `bin`, `obj`,
  `wwwroot/lib` (third-party Bootstrap). Not counted for coverage: the two demo console apps (`ApexPost.Client.Demo`,
  `ApexPost.Courier.Offline.Harness`).
* Baseline = branch `week6-baseline` (commit `ad85572`): the Week 5 code plus only this tooling.
* The scan sends `-Label` as the project version (`baseline`, then `after`), so SonarQube's "previous version" new-code period treats
  every change after the baseline as **new code**.

## 2. Before and after

Four scans, each with the whole test suite (exit code 0 every time):

| Scan | Code | Date | Profile / gate |
|---|---|---|---|
| `baseline` | branch `week6-baseline` (`ad85572`): Week 5 code + coverage tooling | 2026-12-12 21:25 | "Sonar way core" / "Week6 Training Quality Gate" (instance default left from an earlier lab: new issues > 0, new uncovered lines > 10) |
| `after-1` | Week 6 features (security headers, IDOR fix, observability, Admin panel) + the fixes Q-01..Q-10 | 2026-12-12 23:58 | **ApexPost way / ApexPost Gate** (section 3) |
| `after` | + the 10 S3776 refactors and the after-1 new-code issues (Q-11, Q-12, commit `84114ce`) | 2026-12-13 00:25 | ApexPost way / ApexPost Gate |
| `final` | + the last 3 CA1859 issues (Q-13, `3b57f28`, `dd486d8`) | 2026-12-13 00:58 | ApexPost way / ApexPost Gate |

`after-1`, `after` and `final` are sent with the project version `after` (`-Version after`), so the "previous version" new-code
period starts at the baseline analysis and does not move between them. Proof: `quality-gate.json` of each scan has
`"period": {"mode": "PREVIOUS_VERSION", "parameter": "baseline", "date": "2026-12-12T15:54:55+0000"}` (21:24:55 IST).

**What "new code" covered here (important for reading the gate).** SonarQube decides per line, from `git blame`, whether a line
was changed after that date. The Week 6 feature commits (security headers `0803c71` 20:06, observability `9666124` 20:14, Admin
panel `cd50e79` 20:27, IDOR fix `1ab8b8a` 20:28) are *older* than the baseline analysis (21:25), because the baseline was scanned
from the separate `week6-baseline` branch after the features were already committed on `week6-security-admin`. So SonarQube counts
the features as **overall code**, and the new code is only what changed after 21:25: the Sonar fixes, the refactors and the
package pins, **117 new lines to cover** (`final`, screenshot `a1-10-after-gate.png`). Consequences:

* The gate judged the fixes and refactors; the features were judged by the **overall** numbers, which are also clean in `final`:
  0 bugs, 0 vulnerabilities, 0 code smells, 0 hotspots, A/A/A ratings for all 11 140 lines.
* The overall coverage of the features is shown in section 6 (Admin panel 32.2 %).
* Lesson for the next lab: scan the baseline **before** the first feature commit, so the gate sees every feature as new code.

| Measure | Baseline | after-1 | after | final |
|---|---|---|---|---|
| Quality gate | **Passed** (old gate; the first analysis has no new code) | **Passed** (new-code coverage 76.0 %) | **Passed**: new-code coverage **85.1 %** (>= 70), new duplications **0.0 %** (<= 3), Blocker **0**, High **0**, maintainability **A** | **Passed**, same values (85.1 % on 117 new lines, 0.0 %, 0, 0, A) |
| Open issues | **47** | 16 | 3 | **0** |
| Bugs / reliability rating | **3** / **C** | 0 / A | 0 / A | **0** / **A** |
| Vulnerabilities / security rating | **5** / **C** | 1 / C (S7039, new Admin CSP) | 0 / A | **0** / **A** |
| Security hotspots / review rating | 0 / A | 0 / A | 0 / A | **0** / A |
| Code smells / maintainability rating | **39** / A | 15 / A | 3 / A (3 x CA1859, Info) | **0** / **A** |
| Issues by impact (MQR; one issue can have more than one impact) | Blocker 0, **High 12**; Security 17, Reliability 18, Maintainability 37 | Blocker 0, High 10 (S3776); Security 1, Reliability 0, Maintainability 15 | Blocker 0, High 0; Security 0, Reliability 0, Maintainability 3 | Blocker 0, **High 0**; Security **0**, Reliability **0**, Maintainability **0** |
| Methods above cognitive complexity 10 (S3776) | not checked (limit 15: none above it) | **10** | 0 | **0** |
| Coverage, overall / line / branch | 78.5 % / 79.6 % / 73.5 % (674 of 3 299 lines uncovered) | 71.7 % / 74.2 % / 63.0 % (1 046 of 4 049) | 72.3 % / 74.6 % / 64.0 % (1 043 of 4 105) | 72.3 % / 74.6 % / 64.1 % (1 043 of 4 105); **80.1 %** line coverage without the two new projects (section 6) |
| Coverage on new code (gate condition) | - | 76.0 % | 85.1 % | **85.1 %** (117 new lines to cover, 16 uncovered) |
| Duplications | 15.6 % (223 blocks, 2 452 lines) | 0.7 % (4 blocks, 114 lines) | 0.7 % (4 blocks, 114 lines) | **0.7 %** (new code 0.0 %) |
| Technical debt / debt ratio | 75 min / 0.0 % | 60 min / 0.0 % | 0 min / 0.0 % | **0 min** / 0.0 % |
| Lines of code / total cognitive complexity | 12 711 / 679 | 11 074 / 858 | 11 140 / 792 | 11 140 / 792 |
| Vulnerable packages (`dotnet list package --vulnerable --include-transitive`) | **2 High + 1 Moderate** advisories in 7 of 17 projects | none | none (20 of 20 projects) | **none** (20 of 20 projects) |

**Screenshots of the baseline.** The project pages of SonarQube show only the latest analysis, and no screenshot was taken on
12 Dec. The **Activity** page keeps the measures of every analysis, so the before state is shown from there (taken 15 Dec 2026,
mouse on the analysis `Version: baseline` of 12 Dec 21:24): `a1-01-baseline-activity-issues.jpeg` (**47** issues),
`a1-02-baseline-activity-coverage.jpeg` (3 299 lines to cover, 2 625 covered = 79.6 % line coverage) and
`a1-03-baseline-activity-duplications.jpeg` (12 711 lines of code, 2 452 duplicated = 15.6 %). The graphs also show the fall to 0
issues by `final`. The first point of the graphs (18:05, 62 issues, no version) is an earlier run before the baseline settings and
is not used. All other baseline numbers come from the Web API and are in `docs/week6/sonar/baseline/summary.md`; the after state is
in the screenshots listed in section 6.

**How to read three of these numbers (asked in the viva):**

* **Duplications 15.6 % -> 0.7 %** is mostly *not* a code change. The baseline analysed two Swagger exports that existed only on the
  lab VM (`docs/api-docs/swagger-v1.html`, `swagger-v2.html`, never in Git; they also raised the 4 Web:S5725 issues). They were
  deleted before `after-1`. The sign: lines of code went *down* by 1 637 although Week 6 added two projects. Since then the code has
  4 duplicated blocks (114 lines), and new code has 0.0 %.
* **Total cognitive complexity 679 -> 792** went up because Week 6 added code (Admin panel, observability, masking). The rule that
  matters is per method: no method is above 10 any more (S3776: 10 -> 0). The refactor itself took the total from 858 to 792.
* **Overall coverage 78.5 % -> 72.3 %** comes from the two **new projects**, not from losing tests: `ApexPost.Admin` adds 491 lines
  to cover with 333 uncovered (32.2 %) and `ApexPost.Observability` 223 lines with 34 uncovered (84.8 %). Without them the rest of
  the solution has 3 391 lines to cover and 676 uncovered = **80.1 %** line coverage, slightly *above* the baseline's 79.6 %. The
  gate did not see this drop because the Admin panel is overall code here (see "What "new code" covered here" above).

Open issues by type and severity (baseline, 47):

| Type | Blocker | Critical | Major | Minor | Info | Total |
|---|---|---|---|---|---|---|
| Bug | 0 | 0 | 3 | 0 | 0 | 3 |
| Vulnerability | 0 | 0 | 1 | 4 | 0 | 5 |
| Code smell | 0 | 12 | 3 | 0 | 24 | 39 |

Second tool at baseline (`dotnet list package --vulnerable --include-transitive`): **2 High + 1 Moderate advisories** in transitive
packages (SECURITY-FINDINGS.md SEC-01a/b).

## 3. Quality profile "ApexPost way" and quality gate "ApexPost Gate"

**Quality profile** (Policies > Quality profiles > C#): `ApexPost way` = a copy of the built-in "Sonar way core" (121 rules) with
one change: **S3776 Cognitive Complexity threshold 10 instead of 15**. With 15, no method of the baseline was flagged; 10 matches the
Week 5 rule of small, testable methods and found the methods worth refactoring (section 4, Q-11). Copied, not inherited, so a
SonarQube update cannot silently change the threshold back. Assigned to the project. Screenshots `a1-05-profile-s3776.png`,
`a1-06-profile-project.png`.

**Quality gate** (Policies > Quality gates > Create): `ApexPost Gate`, assigned to the project (it replaces the instance default
left over from an earlier lab). All conditions are on **new code** (the "Previous version" new-code period, so: everything changed
after the `baseline` analysis). Screenshot `a1-07-quality-gate.png`.

| Condition | Fails when | Why |
|---|---|---|
| Coverage | **< 70 %** | New code must come with tests (Week 5 strategy). 70 % and not Sonar's 80 %: composition code and Razor markup are proven by integration tests and the admin panel screenshots, not worth chasing with unit tests. |
| Blocker severity issues | **> 0** | A blocker must never be merged. |
| High severity issues | **> 0** | High is MQR mode's equivalent of "Critical" (bugs, vulnerabilities, serious smells). |
| Security hotspots reviewed | **< 100 %** | Every hotspot is looked at by a person and marked Safe or Fixed with a reason (SECURITY-FINDINGS.md). |
| Duplicated lines (%) | **> 3 %** | Copy-paste is the most common cause of a fix that is applied in one place only. |
| Maintainability rating | **worse than A** | Keeps the technical-debt ratio of new code under 5 %. |

Removed from Sonar's recommended set: **"Issues > 0"** (any new issue, even Info, fails the gate). Replaced by the stricter-where-it-
matters pair "Blocker = 0, High = 0" plus "Maintainability rating A": serious problems always stop the merge, small ones are
tracked as debt instead of blocking. Why on new code at all: the gate stops new problems without failing on history; old issues are
reduced step by step (section 4).

Because "Issues > 0" was removed and coverage is 70 % instead of 80 %, SonarQube shows this gate as **not "Clean as You Code"
compliant** (`"caycStatus": "non-compliant"` in `quality-gate.json`). That is the deliberate trade-off described above, not an
oversight; in practice every scan after the baseline still reduced the open issues (47 -> 16 -> 3).

## 4. Fixes

| # | Rule | Type / severity | File | What changed | Commit |
|---|---|---|---|---|---|
| Q-01 | csharpsquid:S6967 (x12) | Code smell / **Critical** | Web controllers (see SECURITY-FINDINGS SEC-14) | **False positive**: `ModelState` is checked for every action by the global `ValidationFilter`; proven by an integration test. Marked in SonarQube with the reason. | - |
| Q-02 | csharpsquid:S1751 | Bug / Major | `ApexPost.Courier.Offline/Storage/CouchbaseScanRepository.cs:131` | A `foreach` that returned in its first pass is now `FirstOrDefault()`: the code says what it does (COUNT returns one row). | `53aaa2f` |
| Q-03 | csharpsquid:S3903 (x2) | Bug / Major | `ApexPost.Client.Demo/Program.cs:112,118` | `TokenHolder` and `BearerHandler` moved to `DemoHandlers.cs`, namespace `ApexPost.Client.Demo`. | `53aaa2f` |
| Q-04 | csharpsquid:S6966 (x2) | Code smell / Major | `ApexPost.Api/Program.cs:88`, `ApexPost.Web/Program.cs:50` | `await app.RunAsync()` instead of the blocking `app.Run()` (also in the new Admin panel). | `53aaa2f` |
| Q-05 | Web:S9379 | Code smell / Major | `ApexPost.Web/Views/Account/Login.cshtml:11` | `autofocus` removed (screen readers jump past the page heading). | `53aaa2f` |
| Q-06 | external_roslyn:CA1873 (x6) | Code smell / Info | `ApiExceptionHandler`, `InMemoryNotificationSink`, `CredentialSeeder`, `DemoDataSeeder`, `ActionFilters`, `RequestLoggingMiddleware` | Logging moved to compile-time `[LoggerMessage]` methods (`ApiLog`, `WebLog`, `InfrastructureLog`); the new Week 6 code uses the same pattern (`ApplicationLog`, `AdminLog`). Same templates, so the structured properties did not change. | `53aaa2f` |
| Q-07 | ASP0015 (x3), ASP0025, ASP0027 (x2), AV0017 | Code smell / Info | Web `SecurityHeadersMiddleware`, `WebServiceRegistration`, both `Program.cs`, `ApiDocumentation` | Typed header properties, `AddAuthorizationBuilder()`, no hand-written `public partial class Program` (.NET 10 makes it public), default value removed. | `53aaa2f` |
| Q-08 | CA1859 (x3), CA1861 (x3), CA1869, SYSLIB1045, CA2244, xUnit2032 | Code smell / Info | seeder, Couchbase repository, tests | Concrete types for private methods; static readonly arrays; one cached `JsonSerializerOptions`; `[GeneratedRegex]`; a **duplicate key** in the test configuration removed; `Assert.IsType(..., exactMatch: false)`. | `53aaa2f` |
| Q-09 | csharpsquid:S2245 | Vulnerability / Major | `DemoDataSeeder.cs:151` | **Accepted** (false positive): seeded `Random` for repeatable fictional demo data, never for secrets (SECURITY-FINDINGS SEC-15). | - |
| Q-10 | Web:S5725 (x4) | Vulnerability / Minor | Swagger UI page | Subresource Integrity added (SECURITY-FINDINGS SEC-16). | `53aaa2f` |
| Q-11 | **S3776 Cognitive Complexity** (limit 10 in "ApexPost way") | Code smell / **Critical** (High) | 10 methods found by the `after-1` scan (`docs/week6/sonar/after-1/`) | All 10 refactored below 10 by extracting named steps; behaviour unchanged, all 434 tests green. Main example (viva): **`BatchSyncService.RunAsync` 22 -> 3** = `UploadSafelyAsync` (try/catch, 2) + `ApplyOutcomes` (decide stop, 4) + `Record` (store one answer, 3). Others: `IpRestrictionMiddleware.IsAllowed` 17 -> 1 (+ `Allows` 4); `DemoDataSeeder.BuildTransactions` 15 -> 1 (+ `AddLines`, `AddTypicalLines`, `Settle`); `ApiScanBatchUploader.UploadBatchAsync` 14 -> 5; `OutboxService.ProcessPendingAsync` 14 -> 9; `ParcelService.UploadScansAsync` 13 -> 7; `ExceptionHandlingMiddleware.InvokeAsync` 12 -> 5; `ReportService.AlertsAsync` 11 -> 0 (+ `AlertsFor` 4); `ValidationFilter.OnActionExecuting` 11 -> 3; harness `Program.cs` (top level) 20 -> 0 (menu moved to `HarnessMenu`). The text the mutation script (`scripts/prove-tests-can-fail.ps1`) looks for was kept, so the Week 5 mutation proof still works. | `84114ce` |
| Q-12 | CA1859 (x3), CA1861, CA1873, S7039 | Code smell / Info; Vulnerability / Major | new Week 6 code (`SensitiveData`, admin tests, Web request log, **Admin CSP**) | Precise return types; static readonly test array; the sanitised path is only built when the log line is written; the Admin panel CSP no longer allows `'unsafe-inline'` styles. | `84114ce` |
| Q-13 | external_roslyn:CA1859 (x3) | Code smell / Info | `ApexPost.Courier.Core/Sync/ApiScanBatchUploader.cs:46`, `ApexPost.Web/Filters/ActionFilters.cs:137,156` | Found by the `after` scan in the helper methods the S3776 refactor (Q-11) had just extracted: `OutcomesFor` returns `List<ScanOutcome>`, `RedirectWithMessage` returns `RedirectToActionResult?`, `RedisplayForm` returns `ViewResult?`. `OnActionExecuting` now collects the answer in one `IActionResult?` (`??=`): a cast on the first operand of `a ?? b ?? c` does not help, because `??` groups from the right (`a ?? (b ?? c)`), so `ViewResult ?? BadRequestObjectResult` had no common type (CS0019, caught by the build on the VM). Lesson: a refactor is new code and gets the same build, tests and scan. | `3b57f28`, `dd486d8` |

## 5. Suppressed rules and why

| Rule | Where | Why |
|---|---|---|
| CA1822 (mark member static) | `ApexPost.Courier.Core/Resilience/ConnectionStatus.cs`, `BannerText` | `[SuppressMessage]` with a justification: the MAUI view `OfflineBanner.xaml` binds `{Binding BannerText}` to the instance; a static property cannot be a binding target. |
| S6967 (12x) | Web controllers | Not suppressed in code; marked **False Positive** in SonarQube, reason in Q-01. |
| S2245 | `DemoDataSeeder` | Not suppressed in code; marked **Accepted** in SonarQube, reason in Q-09. |

Rule: a rule is only suppressed with a written reason in this table and at the code (`// NOSONAR: <reason>` is not used without one).

## 6. After

* **Quality gate Passed** on `ApexPost Gate` in every scan after the baseline. `final`: **0 open issues** (47 -> 16 -> 3 -> 0),
  0 hotspots, ratings A / A / A, debt 0 min, no vulnerable package. Screenshots: `a1-09-after-dashboard.png` and
  `a1-09b-after-dashboard.png` (overall code), `a1-10-after-gate.png` (gate and new code), `a1-11-after-issues.png` (0 issues),
  `a1-12-after-hotspots.png` (0 hotspots), `a1-05-profile-s3776.png` and `a1-06-profile-project.png` (profile).
* **Behaviour unchanged after the refactors:** all 434 tests green, and the Week 5 mutation proof run again on the refactored code
  on **2026-12-13 00:55: 6 of 6 mutations caught** (`docs/week6/a1-mutation-proof-after-refactor.txt`, written with
  `scripts/prove-tests-can-fail.ps1 -LogPath ...` so the Week 5 log stays as it was).

**Line coverage by project (`final`, from `coverage-by-file.json`):**

| Project | Lines to cover | Uncovered | Line coverage | New lines to cover / uncovered |
|---|---|---|---|---|
| ApexPost.Infrastructure | 1 033 | 53 | 94.9 % | 19 / 1 |
| ApexPost.Courier.Core | 234 | 17 | 92.7 % | 12 / 0 |
| ApexPost.Courier.Domain | 27 | 2 | 92.6 % | 0 / 0 |
| ApexPost.Domain | 335 | 36 | 89.3 % | 0 / 0 |
| ApexPost.Courier.Offline | 324 | 35 | 89.2 % | 16 / 0 |
| ApexPost.Observability (Week 6) | 223 | 34 | 84.8 % | 12 / 1 |
| ApexPost.Web | 557 | 155 | 72.2 % | 42 / 7 |
| ApexPost.Application | 464 | 189 | 59.3 % | 8 / 0 |
| ApexPost.Api | 415 | 187 | 54.9 % | 5 / 4 |
| ApexPost.Admin (Week 6) | 491 | 333 | 32.2 % | 3 / 3 |
| ApexPost.Client (NSwag helpers) | 2 | 2 | 0.0 % | 0 / 0 |
| **Total** | **4 105** | **1 043** | **74.6 %** | **117 / 16** |

**Known coverage gaps (honest list, from the top-20 file table in `docs/week6/sonar/final/summary.md`):**

* **Admin panel UI** (`ShipmentForm.razor`, `ShipmentDetails.razor`, `ApiErrorAlert.razor`, `AdminApi`, `AdminAuthenticationStateProvider`):
  the logic classes are unit-tested (41 tests: token expiry, safe return URLs, error translation, form model); the Razor components
  and the HTTP calls are checked by hand and by the screenshots in ADMIN-PANEL.md. Component tests (bUnit) would close this gap.
* **Older code without tests:** `CheckoutService` (83 lines, 0 % covered) and `CatalogueService` (42 lines) in Application, and the
  composition code (`Program.cs`, `ApiDocumentation`, `DevelopmentData`) that runs only when the real host starts. These were
  already uncovered before Week 6 and are listed as technical debt, not hidden.
* What stays open on Sonar: **nothing**. Closed without a code change: S6967 x12 (False Positive) and S2245 (Accepted), section 5.
