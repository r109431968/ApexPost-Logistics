# SECURITY-FINDINGS.md - SAST, remediation and Burp testing (Week 6, A2 + A3)

> Draft. Rows marked **(to fill)** need the numbers or screenshots from your own runs (Sonar baseline/after, Burp).
> Baseline code = branch `week6-baseline` (commit `ad85572`, Week 5 code + coverage tooling only). Fixes = branch `week6-security-admin`.

## 1. Tools used

| Tool | What it checks | Evidence |
|---|---|---|
| **SonarQube Community** (Docker) - security rules and hotspots | hard-coded credentials/secrets (S2068, S6418), SQL built from strings (S2077), certificate validation (S4830), weak crypto, ... | `docs/week6/sonar/<run>/issues.json`, `hotspots.json`, screenshots `a1-*.png` |
| **.NET analyzers** (Roslyn, every build, warnings are errors) + EF Core analyzer EF1002 (interpolated raw SQL) | code quality and security warnings at compile time | build output |
| **`dotnet list package --vulnerable --include-transitive`** + NuGet audit on restore | known CVEs in direct and transitive packages | `docs/week6/sast/<run>-vulnerable-packages.txt` |
| **Burp Suite Community** (A3, dynamic) | authentication, authorization (IDOR, role escalation), injection, headers | screenshots `a3-*.png` |
| Manual review (grep + reading) | every raw SQL call, every `Html.Raw` / `MarkupString`, token storage, config and Git history | this document |

## 2. Findings

| ID | Tool | Category | File and line | Severity | Status | Fix commit | Reasoning |
|---|---|---|---|---|---|---|---|
| SEC-01 | Review | Vulnerable dependencies (process) | `Directory.Build.props` (`<NuGetAudit>false</NuGetAudit>`) | Medium | **Fixed** | `0803c71` | The NuGet audit was switched off, so a package with a known CVE built silently (SEC-01a/b prove it). Now on for all packages, transitive too; high/critical advisories fail the build, low/moderate stay visible as warnings. |
| SEC-01a | `dotnet list package --vulnerable --include-transitive` | Vulnerable dependency | `System.Security.Cryptography.Pkcs` 9.0.11 (transitive, via Microsoft.Data.SqlClient) in Infrastructure, Api, Web and all test projects | **High** (GHSA-846f-f764-76mx, CVE-2026-84008, DoS in `SignedCms.CheckSignature`) + Moderate (GHSA-2fmv-rv2c-59x7, CVE-2026-70162) | **Fixed** | `53aaa2f` | Pinned `System.Security.Cryptography.Pkcs` 10.0.16 in `ApexPost.Infrastructure.csproj` (patched from 10.0.13); every project that references Infrastructure gets it. Evidence: `docs/week6/sast/baseline-vulnerable-packages.txt` (before) and `after-vulnerable-packages.txt` / `final-vulnerable-packages.txt` (no vulnerable package in any of the 20 projects). |
| SEC-01b | `dotnet list package --vulnerable --include-transitive` | Vulnerable dependency | `Microsoft.Bcl.Cryptography` 10.0.2 (transitive, via Microsoft.IdentityModel.Tokens / JWT) in Api, Specs, UnitTests, Api.IntegrationTests | **High** (GHSA-jhxf-6qff-p2jg, CVE-2026-128145, DoS through crafted JSON/CBOR) | **Fixed** | `53aaa2f` | Pinned `Microsoft.Bcl.Cryptography` 10.0.16 (the fixed version) in `ApexPost.Api.csproj`. The same advisory covers the .NET 10 runtime up to 10.0.15, so the lab VM runtime must be **10.0.16 or newer** (`dotnet --list-runtimes`). |
| SEC-01c | **NuGet audit** (restore of the new code, NU1903) | Vulnerable dependency | `Microsoft.Extensions.Validation` 10.0.14 (transitive, via `Microsoft.AspNetCore.Components.QuickGrid` 10.0.14) in `ApexPost.Admin.Tests` | **High** (GHSA-rqwp-67g9-2w53, CVE-2026-136568, DoS through quadratic error accumulation during validation) | **Fixed** | (see git log) | Found by the audit switched on in SEC-01: the build stopped (NU1903 as error) before the code could ship. QuickGrid raised to 10.0.16, which brings the patched package. The same advisory covers the ASP.NET Core 10 runtime up to 10.0.15, so the VM runtime must be 10.0.16. |
| SEC-02 | Review (+ Sonar S2077 if raised) | SQL injection | `Infrastructure/Persistence/Sql/Reporting/SqlReportService.cs` (4x `SqlQueryRaw`), `Infrastructure/Persistence/Repositories/Repositories.cs:169` | - | **Not vulnerable (reviewed)** | - | The SQL text is a constant; every value goes in as a typed `SqlParameter` (`@FromUtc`, `@BranchCode`, `@Count`, ...). Nothing a user sends is concatenated into SQL. EF Core LINQ queries are parameterised by EF. |
| SEC-03 | Review (Sonar S2077 **not raised**) | SQL injection | `ApexPost.Api.IntegrationTests/ApiFactory.cs:69`, `ApexPost.IntegrationTests/Support/ApexFactory.cs:127`, `ApexPost.Specs/Support/SpecsApiFactory.cs:54` | Low | **Not vulnerable (reviewed)** | - | Test-only `DROP DATABASE [<name>]`; the name is generated in the class (`ApexPostDb_ApiTest_` + a GUID), never input. A database name cannot be a parameter in T-SQL. S2077 is a security hotspot rule; SonarQube raised **0 hotspots** in all four scans (baseline, after-1, after, final), so there was nothing to mark. |
| SEC-04 | **Burp** (A3, headers) | Missing security headers | `ApexPost.Api/Program.cs` | Medium | **Fixed** | `0803c71` | The API sent no CSP, `X-Content-Type-Options`, `X-Frame-Options` or `Cache-Control`. `SecurityHeadersMiddleware` adds them to every response (also 401/404/500); token responses are `no-store`. Tests: `SecurityHeadersTests` (6). Re-test in Burp: **(screenshot a3-headers-after.png)**. |
| SEC-05 | **Burp** (A3, IDOR) | Broken access control | `ApexPost.Api/Controllers/V2/ScansV2Controller.cs` (`List`), `Controllers/ScansController.cs` (`List`) | High | **Fixed** | `1ab8b8a` | courier008 could read courier007's scans (and recipients' signature names) by changing the tracking number in `GET /api/v2/shipments/{tracking}/scans`. Now a courier only gets the scans they recorded; an admin gets all. Tests: `ScanAuthorizationTests` (3). |
| SEC-06 | Review | XSS | `ApexPost.Web/Views/**`, `ApexPost.Admin/Components/**`, API error responses | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | No `Html.Raw`, no `MarkupString`; Razor encodes all output; the API writes errors as JSON (`application/problem+json`, encoded by System.Text.Json); CSP `script-src 'self'` on Web and Admin as a second layer. |
| SEC-07 | Review | Insecure storage | `ApexPost.Courier/Services/SecureStorageTokenStore.cs`, `ApexPost.Admin/Auth/*` | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | Courier token: MAUI `SecureStorage` (Keystore / Keychain / DPAPI). Admin token: only in server memory + Data Protection-encrypted tab storage. Passwords: PBKDF2 (600 000 iterations) in the Web app. |
| SEC-08 | Review + masking tests | Sensitive data in logs | `ApexPost.Observability/Masking/*` | Medium | **Prevented** | `9666124` | Tokens, passwords, API keys and recipient data are masked by a destructuring policy and an enricher on every logger (OBSERVABILITY.md section 3). Tests: `SensitiveDataMaskingTests`. |
| SEC-09 | Review + Git history scan | Hard-coded secrets | `appsettings*.json`, all `*.cs`, full history (`git log -p --all`) | - | **No real secret** -> demo on `week6-vuln-demo` | - | Connection string, JWT signing key, demo password and partner key come from user-secrets / environment (`scripts/set-dev-secrets.ps1`). The history scan found only placeholders. Test factories use fictional test-only values (`Test-Passw0rd-2026!`, `test-only-signing-key-...`) that exist nowhere else (accepted, see SEC-10). |
| SEC-10 | Review (Sonar S2068/S6418 **not raised**) | Hard-coded credentials | test factories (`ApiFactory.cs:23,25`, `ApexFactory.cs:24-25`, `SpecsApiFactory.cs:15-16`) | Low | **Accepted risk** | - | Fictional values for in-memory test hosts; they protect nothing real and are never used by a running environment. SonarQube did not flag them in any scan (0 hotspots, no S6418 issue); the hard-coded-secret detection itself is shown on `week6-vuln-demo`. |
| SEC-11 | Review (Sonar S4830 **not raised**) | Certificate validation | `ApexPost.Client.Demo/Program.cs` | Low | **Safe (reviewed)** | - | Accepts the ASP.NET Core development certificate only in `#if DEBUG` and only for loopback addresses; never in a Release build. S4830 is a hotspot rule and SonarQube raised 0 hotspots, so this was found by reading the code. |
| SEC-12 | Review | Session after sign-out | `ApexPost.Admin` / API JWT | Low | **Accepted risk** | - | JWTs are stateless: a copied token stays valid until it expires. Kept small by the 15-minute lifetime; the Admin panel never exposes the token to the browser. |
| SEC-13 | Review | Open redirect | `ApexPost.Admin/Services/LocalReturnUrl.cs` | - | **Prevented** | `cd50e79` | `?returnUrl=` only accepts local paths. Tests: `LocalReturnUrlTests`. |
| SEC-14 | SonarQube S6967 (12 issues; Critical; impact Security **High**) | Input validation | `ApexPost.Web/Controllers/AccountController.cs:25`, `CatalogueController.cs:31,48`, `StaffController.cs:21,49`, `TransactionsController.cs:70,80,93,110,128,144,159` | High | **False positive** | - | Sonar wants `ModelState.IsValid` in every POST action. The Web app checks it ONCE for every action in the global `ValidationFilter` (`WebServiceRegistration.cs`, `options.Filters.Add<ValidationFilter>(-500)`, Week 2): an invalid model never reaches the action (view redisplayed, redirect with a message, or 400 ValidationProblemDetails). Proven by `AuditAndFilterTests.The_login_form_is_redisplayed_when_the_model_is_invalid`. Marked "False Positive" in SonarQube with this reason. |
| SEC-15 | SonarQube S2245 (Major) | Weak random | `ApexPost.Infrastructure/Seeding/DemoDataSeeder.cs:151` | Low | **False positive / accepted** | - | `new Random(RandomSeed)` makes the **fictional demo data** repeatable (same seed = same demo transactions every time). It is never used for anything secret (tokens, passwords, keys use `RandomNumberGenerator`). Marked "Accept" in SonarQube. |
| SEC-16 | SonarQube Web:S5725 (4, Minor) | Remote script without integrity check | `docs/api-docs/swagger-v1.html:4,6`, `swagger-v2.html:4,6` (local, untracked copies on the lab VM, not in the repository) and the same pattern in `ApexPost.Api/Composition/SwaggerPage.cs` | Low | **Fixed** | `53aaa2f` | The Swagger UI page loaded CSS/JS from a CDN without Subresource Integrity, so a changed CDN file would run in the page. Now loaded from jsDelivr (exact npm files) with `integrity="sha384-..."` and `crossorigin="anonymous"`; the API CSP for /swagger allows only that host. The untracked local HTML copies were deleted from the VM. |
| SEC-17 | SonarQube security hotspots | - | whole solution | - | **0 hotspots** in every scan | - | Nothing to review at baseline, after-1, after or final (`a1-12-after-hotspots.png`); any hotspot on new code must be reviewed (quality gate condition). |
| SEC-18 | SonarQube S7039 (`after-1` scan, Major; Security) | Content Security Policy too permissive | `ApexPost.Admin/Program.cs:41` (new Week 6 code) | Medium | **Fixed** | `84114ce` | The first Admin panel CSP allowed `style-src 'unsafe-inline'`, so injected markup could style the page (and inline styles are a common XSS foothold). The panel needs no inline styles (Bootstrap and `app.css` are files), so the policy is now `default-src 'self'; script-src 'self'; style-src 'self'; ...`. The `after` scan shows 0 vulnerabilities. Caught by the quality gate's new-code scan before the merge, which is the point of the gate. |

### Before and after (numbers from the scans)

| Measure | Baseline (`week6-baseline`) | after-1 | after | final |
|---|---|---|---|---|
| SonarQube vulnerabilities / security rating | **5** / C (4 x Web:S5725, 1 x S2245) | 1 / C (S7039, SEC-18) | 0 / A | **0** / **A** |
| SonarQube issues with a Security impact (MQR) | **17** (12 x S6967, 4 x Web:S5725, 1 x S2245) | 1 | 0 | **0** |
| Security hotspots | 0 | 0 | 0 | **0** (`a1-12-after-hotspots.png`) |
| Vulnerable packages | **2 High + 1 Moderate** advisories, 7 of 17 projects | none | none, 20 of 20 projects | **none**, 20 of 20 projects (`final-vulnerable-packages.txt`) |
| NuGet audit at restore | **off** (`NuGetAudit=false`) | on, NU1903/NU1904 fail the build (it stopped SEC-01c) | on | on |

Sources: `docs/week6/sonar/<scan>/summary.md`, `docs/week6/sast/<scan>-vulnerable-packages.txt`. The S6967 (12) and S2245 (1)
issues are closed as False Positive / Accepted with the reasons in SEC-14 and SEC-15, so they no longer count as open.

## 3. Demonstrations on `week6-vuln-demo` (never merged)

Three of the required categories have **no real instance** in ApexPost (XSS SEC-06, insecure storage SEC-07, hard-coded secret
SEC-09), so each is planted on the separate branch `week6-vuln-demo` in one clearly labelled vulnerable commit, caught by the tools,
and removed again in a fix commit; SQL injection is shown the same way. The branch is **never merged**; details and run steps in
`VULN-DEMO.md` on that branch. All values are fictional.

| # | Category | Vulnerable / fix commit | Caught by | Evidence (filled from the runs) |
|---|---|---|---|---|
| D-1 | SQL injection: `FromSqlRaw($"... '{city}'")` | `e55f61e` / `473204a` (`FromSql` = parameters, + `VulnDemoSqlInjectionTests`) | build (EF1002 as error), SonarQube S2077 + external EF1002, Burp (`' OR 1=1--` returns everything; `WAITFOR DELAY`) | **(to fill)** `a2-demo-vulnerable.md`, `a2-sqli-burp-before/after.png`, `sonar/demo-2-vulnerable/` |
| D-2 | Stored XSS: recipient name as `MarkupString` in the Admin panel | `ffa8b80` / `c7990f4` | code review (`git grep "(MarkupString)"`), browser/Burp; the Admin CSP blocked the inline script (defence in depth) but the injected link worked | **(to fill)** `a2-xss-before/after.png` |
| D-3 | Insecure storage: access token in `localStorage` | `6272b4f` / `f66c770` | code review (`git grep "localStorage.setItem"`), browser DevTools | **(to fill)** `a2-storage-before/after.png` |
| D-4 | Hard-coded secrets: JWT signing secret + DB password | `fc8ff06` / `04aa5a7` | SonarQube S6418 / S2068 hotspots (gate fails: hotspots not reviewed), Week 5 unit test for the random Development key fails | **(to fill)** `sonar/demo-2-vulnerable/hotspots.json`, `a2-sonar-gate-failed.png` |

Separate SonarQube project `ApexPost-VulnDemo`, scanned three times with `-NoScm` (new code by comparison with the previous
analysis, because the demo commits are older than the first scan): **clean** `5ecd0f9` -> **all vulnerable** `fc8ff06` (gate must
fail) -> **all fixed** (gate passes again). Lesson recorded for D-4: deleting a secret from the code does not remove it from Git
history; a real leak also needs **rotation**.

## 4. Burp testing (A3)

Setup: Burp Suite Community, Proxy listener 127.0.0.1:8080, Burp CA trusted in the browser; API at `https://localhost:7241`,
Web at `https://localhost:7141`, Admin at `https://localhost:7341`. **Only these local applications were tested.**
Tokens are taken from `POST /api/v2/auth/token` (admin / courier007 / courier008) in Repeater. Decoder is used to read and
change the JWT payload.

| # | Area | Request (Repeater) | Expected | Actual | Result |
|---|---|---|---|---|---|
| B-01 | Auth: missing JWT | `GET /api/v2/shipments/APX-10000001` without `Authorization` | 401 problem+json, `WWW-Authenticate: Bearer` | (to fill) | |
| B-02 | Auth: tampered JWT | Decoder: base64url-decode the payload, change `"role":"Courier"` to `"Admin"`, encode, send with the old signature | 401 (`invalid_token`, signature) | (to fill) | |
| B-03 | Auth: `alg:none` | header `{"alg":"none"}`, empty signature | 401 | (to fill) | |
| B-04 | Auth: expired JWT | a token older than 15 minutes (or API restarted with a new key) | 401 `error="invalid_token", error_description="The token expired..."` | (to fill) | |
| B-05 | Partner key missing | `GET /api/v2/partner/shipments/APX-10000001` without `X-Api-Key` | 401 | (to fill) | |
| B-06 | Partner key wrong | same with `X-Api-Key: wrong` | 401 | (to fill) | |
| B-07 | IDOR: other courier's scans | courier008 token, `GET /api/v2/shipments/APX-10000004/scans` after courier007 uploaded a scan | only courier008's scans | **Before (week6-baseline): courier007's scans were returned. After `1ab8b8a`: none.** (screenshots) | Fixed (SEC-05) |
| B-08 | IDOR: upload for another courier | courier007 token, body `"courierId":"courier-008"` | 403 | (to fill) | |
| B-09 | Role escalation | courier007 token, `DELETE /api/v2/shipments/APX-10000001`, `POST /api/v2/shipments` | 403 | (to fill) | |
| B-10 | SQL injection (filter) | `GET /api/v2/shipments?city=' OR 1=1--` and `?city=x'; WAITFOR DELAY '0:0:5'--` | 200 with 0 items, no delay (parameterised) | (to fill) | |
| B-11 | SQL injection (body) | `POST /api/v2/shipments` with `"recipientName":"x'); DROP TABLE Parcels;--"` | 201 stored as text, or 400 by validation; table intact | (to fill) | |
| B-12 | XSS (body -> UI) | create a shipment with `"recipientName":"<script>alert(1)</script>"`, open it in the Admin panel | shown as text, no script runs | (to fill) | |
| B-13 | XSS (error message) | `GET /api/v2/shipments/<script>` | 404 problem+json, payload not reflected unencoded | (to fill) | |
| B-14 | Headers: API | any API response | CSP `default-src 'none'`, nosniff, DENY, `no-store`; HSTS outside Development | **Before: none. After `0803c71`: all.** (screenshots) | Fixed (SEC-04) |
| B-15 | Headers + cookies: Web | `GET https://localhost:7141/` and sign-in response | CSP, nosniff, DENY; auth cookie `Secure; HttpOnly; SameSite=Strict` | (to fill) | |
| B-16 | Rate limit | 11 sign-ins in a minute (Intruder is slow in Community; Repeater x11 is enough) | 429 after 10 | (to fill) | |
| B-17 | Trace header | any API request with `traceparent: 00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01` added in Repeater | API log line and `X-Correlation-Id` response header show `0af7651916cd43dd8448eb211c80319c`; the trace appears in the dashboard | (to fill) | |

Screenshots: `docs/week6/a3-<#>-<short-name>.png` (Proxy history, Repeater request/response, Decoder for B-02/B-03).

**Automatic re-test.** `scripts/security-smoke.ps1` sends the same 17 cases as plain HTTP requests and writes the table to `docs/week6/a3-security-smoke-<label>.md`: `-Label before` on `week6-baseline` (the IDOR B-07 and the headers B-14 fail there) and `-Label after` on `week6-security-admin` (all pass; B-12 stays a manual look at the Admin panel). Burp shows each attack being built by hand; the script proves the fixes hold every time it runs.
