# QUALITY-REPORT.md - SonarQube code quality and quality gate (Week 6, A1)

> Draft. Values marked **(to fill)** come from `docs/week6/sonar/baseline/summary.md` and `docs/week6/sonar/after/summary.md`,
> which `scripts/sonar-scan.ps1` writes. Screenshots: `docs/week6/a1-*.png`.

## 1. Set-up

* SonarQube Community Build **(version, to fill)** in Docker, `http://localhost:9000`, project key `ApexPost-Logistics` (container `week6-sonarqube`). New code definition: **Previous version**.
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

## 2. Baseline (before any fix)

| Measure | Baseline | After |
|---|---|---|
| Quality gate | (to fill) | (to fill) |
| Bugs / Reliability rating | (to fill) | (to fill) |
| Vulnerabilities / Security rating | (to fill) | (to fill) |
| Security hotspots (reviewed %) | (to fill) | (to fill) |
| Code smells / Maintainability rating | (to fill) | (to fill) |
| Coverage (line / branch) | (to fill) | (to fill) |
| Duplications | (to fill) | (to fill) |
| Technical debt / debt ratio | (to fill) | (to fill) |
| Lines of code | (to fill) | (to fill) |

Open issues by severity (baseline): **(paste the table from `baseline/summary.md`)**.

## 3. Quality gate "ApexPost Gate"

Created in SonarQube (Quality Gates > Create), set as the default for the project. Conditions on **new code**:

| Condition | Threshold | Why |
|---|---|---|
| Coverage on new code | **>= 70 %** | New code must come with tests (Week 5 strategy). 70 % and not 90 %: composition code (`Program.cs`, Razor markup) is proven by integration tests and screenshots, not worth chasing with unit tests. |
| New Blocker issues (`new_blocker_violations` / High impact) | **= 0** | A blocker is a bug or vulnerability that must never be merged. |
| New Critical issues (`new_critical_violations`) | **= 0** | Same for critical. Major and lower are allowed but tracked as debt. |
| Security hotspots reviewed on new code | **= 100 %** | Every hotspot is looked at by a person and marked Safe/Fixed with a reason (SECURITY-FINDINGS.md). |
| Duplicated lines on new code | **<= 3 %** | Copy-paste is the most common cause of a fix that is applied in one place only. |
| Maintainability rating on new code | **A** | Keeps the debt ratio of new code under 5 %. |

Why on new code: the gate must stop new problems without failing the build for history; old issues are reduced step by step (section 4).

## 4. Fixes

| # | Rule | File | What changed | Commit |
|---|---|---|---|---|
| Q-01 | (code smell, to fill) | | | |
| Q-02 | (code smell, to fill) | | | |
| Q-03 | (code smell, to fill) | | | |
| Q-04 | S3776 Cognitive Complexity (to fill: method with the highest value) | | refactored from (n) to (m), below 15; tests still green | |
| Q-1x | every Critical / Blocker issue | | fixed, or false positive with reason | |

## 5. Suppressed rules and why

| Rule | Where | Why |
|---|---|---|
| (to fill, if any) | | |

Rule: a rule is only suppressed with a written reason in this table and at the code (`// NOSONAR: <reason>` is not used without one).

## 6. After

(to fill: the "after" column in section 2, screenshot of the passed quality gate, `docs/week6/sonar/after/summary.md`)
