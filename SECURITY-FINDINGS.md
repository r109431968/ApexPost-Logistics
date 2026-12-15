# SECURITY-FINDINGS.md - SAST, remediation and Burp testing (Week 6, A2 + A3)

> Results of the runs on the lab VM (13-14 Dec 2026).
> Baseline code = branch `week6-baseline` (commit `ad85572`, Week 5 code + coverage tooling only). Fixes = branch `week6-security-admin`.

## 1. Tools used

| Tool | What it checks | Evidence |
|---|---|---|
| **SonarQube Community** (Docker) - security rules and hotspots | hard-coded credentials/secrets (S2068, S6418, secrets:S6703), SQL built from strings (S2077), certificate validation (S4830), weak crypto, ... (in SonarQube 26.11 these come as Vulnerability issues) | `docs/week6/sonar/<run>/issues.json`, `hotspots.json`, screenshots `a1-*.png`, `a2-sonar-*.png` |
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
| SEC-01c | **NuGet audit** (restore of the new code, NU1903) | Vulnerable dependency | `Microsoft.Extensions.Validation` 10.0.14 (transitive, via `Microsoft.AspNetCore.Components.QuickGrid` 10.0.14) in `ApexPost.Admin.Tests` | **High** (GHSA-rqwp-67g9-2w53, CVE-2026-136568, DoS through quadratic error accumulation during validation) | **Fixed** | `03cd292` | Found by the audit switched on in SEC-01: the build stopped (NU1903 as error) before the code could ship. QuickGrid raised to 10.0.16, which brings the patched package. The same advisory covers the ASP.NET Core 10 runtime up to 10.0.15, so the VM runtime must be 10.0.16. |
| SEC-02 | Review (Sonar S2077 **not raised** in any scan) | SQL injection | `Infrastructure/Persistence/Sql/Reporting/SqlReportService.cs` (4x `SqlQueryRaw`), `Infrastructure/Persistence/Repositories/Repositories.cs:169` | - | **Not vulnerable (reviewed)** | - | The SQL text is a constant; every value goes in as a typed `SqlParameter` (`@FromUtc`, `@BranchCode`, `@Count`, ...). Nothing a user sends is concatenated into SQL. EF Core LINQ queries are parameterised by EF. |
| SEC-03 | Review (Sonar S2077 **not raised**) | SQL injection | `ApexPost.Api.IntegrationTests/ApiFactory.cs:69`, `ApexPost.IntegrationTests/Support/ApexFactory.cs:127`, `ApexPost.Specs/Support/SpecsApiFactory.cs:54` | Low | **Not vulnerable (reviewed)** | - | Test-only `DROP DATABASE [<name>]`; the name is generated in the class (`ApexPostDb_ApiTest_` + a GUID), never input. A database name cannot be a parameter in T-SQL. S2077 was not raised on these lines in any of the four scans (baseline, after-1, after, final); the demo D-1 (section 3) shows that the rule does fire on SQL built from user input. |
| SEC-04 | **Burp** (A3, headers) | Missing security headers | `ApexPost.Api/Program.cs` | Medium | **Fixed** | `0803c71` | The API sent no CSP, `X-Content-Type-Options`, `X-Frame-Options` or `Cache-Control`. `SecurityHeadersMiddleware` adds them to every response (also 401/404/500); token responses are `no-store`. Tests: `SecurityHeadersTests` (6). Re-test in Burp: B-14 in section 4 (the headers are visible in `a3-07-idor-after.png`) and in the smoke report `a3-security-smoke-after.md`. |
| SEC-05 | **Burp** (A3, IDOR) | Broken access control | `ApexPost.Api/Controllers/V2/ScansV2Controller.cs` (`List`), `Controllers/ScansController.cs` (`List`) | High | **Fixed** | `1ab8b8a` | courier008 could read courier007's scans (and recipients' signature names) by changing the tracking number in `GET /api/v2/shipments/{tracking}/scans`. Now a courier only gets the scans they recorded; an admin gets all. Tests: `ScanAuthorizationTests` (3). |
| SEC-06 | Review | XSS | `ApexPost.Web/Views/**`, `ApexPost.Admin/Components/**`, API error responses | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | No `Html.Raw`, no `MarkupString`; Razor encodes all output; the API writes errors as JSON (`application/problem+json`, encoded by System.Text.Json); CSP `script-src 'self'` on Web and Admin as a second layer. |
| SEC-07 | Review | Insecure storage | `ApexPost.Courier/Services/SecureStorageTokenStore.cs`, `ApexPost.Admin/Auth/*` | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | Courier token: MAUI `SecureStorage` (Keystore / Keychain / DPAPI). Admin token: only in server memory + Data Protection-encrypted tab storage. Passwords: PBKDF2 (600 000 iterations) in the Web app. |
| SEC-08 | Review + masking tests | Sensitive data in logs | `ApexPost.Observability/Masking/*` | Medium | **Prevented** | `9666124` | Tokens, passwords, API keys and recipient data are masked by a destructuring policy and an enricher on every logger (OBSERVABILITY.md section 3). Tests: `SensitiveDataMaskingTests`. |
| SEC-09 | Review + Git history scan | Hard-coded secrets | `appsettings*.json`, all `*.cs`, full history (`git log -p --all`) | - | **No real secret** -> demo on `week6-vuln-demo` | - | Connection string, JWT signing key, demo password and partner key come from user-secrets / environment (`scripts/set-dev-secrets.ps1`). The history scan found only placeholders. Test factories use fictional test-only values (`Test-Passw0rd-2026!`, `test-only-signing-key-...`) that exist nowhere else (accepted, see SEC-10). |
| SEC-10 | Review (Sonar S2068/S6418 **not raised**) | Hard-coded credentials | test factories (`ApiFactory.cs:23,25`, `ApexFactory.cs:24-25`, `SpecsApiFactory.cs:15-16`) | Low | **Accepted risk** | - | Fictional values for in-memory test hosts; they protect nothing real and are never used by a running environment. SonarQube did not flag them in any scan (no S2068 / S6418 issue); the hard-coded-secret detection itself is shown on `week6-vuln-demo` (D-4: S6418 and secrets:S6703 as Blocker issues). |
| SEC-11 | Review (Sonar S4830 **not raised**) | Certificate validation | `ApexPost.Client.Demo/Program.cs` | Low | **Safe (reviewed)** | - | Accepts the ASP.NET Core development certificate only in `#if DEBUG` and only for loopback addresses; never in a Release build. SonarQube did not raise S4830 in any scan, so this was found by reading the code. |
| SEC-12 | Review | Session after sign-out | `ApexPost.Admin` / API JWT | Low | **Accepted risk** | - | JWTs are stateless: a copied token stays valid until it expires. Kept small by the 15-minute lifetime; the Admin panel never exposes the token to the browser. |
| SEC-13 | Review | Open redirect | `ApexPost.Admin/Services/LocalReturnUrl.cs` | - | **Prevented** | `cd50e79` | `?returnUrl=` only accepts local paths. Tests: `LocalReturnUrlTests`. |
| SEC-14 | SonarQube S6967 (12 issues; Critical; impact Security **High**) | Input validation | `ApexPost.Web/Controllers/AccountController.cs:25`, `CatalogueController.cs:31,48`, `StaffController.cs:21,49`, `TransactionsController.cs:70,80,93,110,128,144,159` | High | **False positive** | - | Sonar wants `ModelState.IsValid` in every POST action. The Web app checks it ONCE for every action in the global `ValidationFilter` (`WebServiceRegistration.cs`, `options.Filters.Add<ValidationFilter>(-500)`, Week 2): an invalid model never reaches the action (view redisplayed, redirect with a message, or 400 ValidationProblemDetails). Proven by `AuditAndFilterTests.The_login_form_is_redisplayed_when_the_model_is_invalid`. Marked "False Positive" in SonarQube with this reason. |
| SEC-15 | SonarQube S2245 (Major) | Weak random | `ApexPost.Infrastructure/Seeding/DemoDataSeeder.cs:151` | Low | **False positive / accepted** | - | `new Random(RandomSeed)` makes the **fictional demo data** repeatable (same seed = same demo transactions every time). It is never used for anything secret (tokens, passwords, keys use `RandomNumberGenerator`). Marked "Accept" in SonarQube. |
| SEC-16 | SonarQube Web:S5725 (4, Minor) | Remote script without integrity check | `docs/api-docs/swagger-v1.html:4,6`, `swagger-v2.html:4,6` (local, untracked copies on the lab VM, not in the repository) and the same pattern in `ApexPost.Api/Composition/SwaggerPage.cs` | Low | **Fixed** | `53aaa2f` | The Swagger UI page loaded CSS/JS from a CDN without Subresource Integrity, so a changed CDN file would run in the page. Now loaded from jsDelivr (exact npm files) with `integrity="sha384-..."` and `crossorigin="anonymous"`; the API CSP for /swagger allows only that host. The untracked local HTML copies were deleted from the VM. Test: `SecurityHeadersTests.SwaggerPage_LoadsCdnFilesOnlyWithIntegrityHashes` (every external `<script>`/`<link>` has `integrity="sha384-..."` and `crossorigin`). |
| SEC-17 | SonarQube security hotspots | - | whole solution | - | **0 hotspots** in every scan | - | Nothing to review at baseline, after-1, after or final (`a1-12-after-hotspots.png`); any hotspot on new code must be reviewed (quality gate condition). Note: SonarQube 26.11 reports S2077, S2068 and S6418 as Vulnerability issues, not hotspots (section 3), so these checks show up in the vulnerability counts, not here. |
| SEC-18 | SonarQube S7039 (`after-1` scan, Major; Security) | Content Security Policy too permissive | `ApexPost.Admin/Program.cs:41` (new Week 6 code; now `Services/AdminSecurityHeaders.cs`) | Medium | **Fixed** | `84114ce` | The first Admin panel CSP allowed `style-src 'unsafe-inline'`, so injected markup could style the page (and inline styles are a common XSS foothold). The panel needs no inline styles (Bootstrap and `app.css` are files), so the policy is now `default-src 'self'; script-src 'self'; style-src 'self'; ...`. The `after` scan shows 0 vulnerabilities. Caught by the quality gate's new-code scan before the merge, which is the point of the gate. Tests: `AdminSecurityHeadersTests` (2: every header is set; the policy has no `unsafe-` source and forbids framing). |
| SEC-19 | **Burp** (A3, B-15, Proxy history of the Web sign-in) | Cookie flags | `ApexPost.Web/Composition/WebServiceRegistration.cs` (`AddControllersWithViews`) | Low | **Fixed** | `15baf26` | The auth (`.ApexPost.Auth`) and antiforgery cookies were already `Secure; HttpOnly; SameSite=Strict`, but the TempData cookie (flash messages, `.AspNetCore.Mvc.CookieTempDataProvider`) came with the framework defaults: no `Secure`, `SameSite=Lax`. It holds no secret and the site is HTTPS-only, so the risk was low; it now gets the same hardening (`AddCookieTempDataProvider`: `.ApexPost.TempData`, Secure always, HttpOnly, Strict). The first `after` run of `security-smoke.ps1` had passed B-15 because it checked the joined `Set-Cookie` text; the script now checks every cookie on its own. Test: `AuthenticationTests.Every_cookie_of_the_login_page_and_the_login_is_secure_httponly_and_samesite_strict`. |
| SEC-20 | **Own review of the evidence** (text search of the 148 Week 6 screenshots before the hand-in) | Secret in evidence | `docs/week6/a4-3-gcroot-before.png` (commit `6e21681`) | Low | **Fixed** | `2af602f` | A screenshot of the dump analysis also caught Notepad tabs whose titles showed the first characters of a SonarQube project token (`sqp_...`, about 10 characters; the full token was not visible). Too short to use, but a secret that has left its place is treated as known: the screenshot was cropped (and renamed `a4-3-dump-stat-before.png`, which is what it shows), and **both SonarQube tokens (project and user) were revoked on 15 Dec 2026**, because the old image stays in the Git history. Lesson: check every screenshot for other windows before committing it; tokens go into an environment variable for one session, never into a file or a note. Three more screenshots were cropped in the same review to remove browser tabs (no secrets). |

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

Run on the lab VM on 2026-12-13 (21:10-23:49) with `scripts/vuln-demo-probe.ps1` (static and live checks), Burp Repeater, the
browser's DevTools and three SonarQube scans. Probe reports: `docs/week6/a2-demo-vulnerable.md`, `a2-demo-fixed.md`.

| # | Category | Vulnerable / fix commit | Caught by (vulnerable state, `fc8ff06`) | After the fix (branch tip) | Evidence |
|---|---|---|---|---|---|
| D-1 | SQL injection: `FromSqlRaw($"... '{city}'")` | `e55f61e` / `473204a` (`FromSql` = parameters, + `VulnDemoSqlInjectionTests`) | **Build**: `error EF1002` (CitySearch.cs:16), build FAILED. **SonarQube**: S2077 "Use a parameterized query" (Vulnerability, CitySearch.cs:15) + external EF1002. **Burp / probe** (`GET /api/v2/demo/tracking-numbers`): `city=Northvale` 11 rows; `' OR 1=1--` and `x' OR 'a'='a` **34 rows = every shipment**; `x'; WAITFOR DELAY '0:0:5'--` answered after **5.05 s** (the injected command ran) | Build OK, 0 EF1002; `' OR 1=1--`, `x' OR 'a'='a`, `WAITFOR` -> **0 rows**, WAITFOR in **0.02 s** (the input is a parameter value, never SQL); `Northvale` still 12 rows | `a2-sqli-burp-before.png` (200 + full list), `a2-sqli-burp-after.png` (200 + `[]`), `a2-sonar-new-issues.png` |
| D-2 | Stored XSS: recipient name as `MarkupString` in the Admin panel | `ffa8b80` / `c7990f4` | **Code search** `(MarkupString)`: 1 hit (ShipmentDetails.razor:63). **Browser**: the name `<a href=...>Verify your account</a><img src=x onerror=alert(1)>` was rendered as a real link + broken image; the console shows the Admin CSP (`script-src 'self'`) **blocking** the inline `onerror` handler, so defence in depth stopped the script but not the phishing link. SonarQube Community: not detected (no taint analysis for Razor) | 0 hits; the **same stored payload** (shipment `APX-65700600`, created during the vulnerable run) is shown as text; no CSP violation in the console | `a2-xss-before.png`, `a2-xss-after.png` |
| D-3 | Insecure storage: access token in `localStorage` | `6272b4f` / `f66c770` | **Code search** `localStorage.setItem`: 1 hit (Login.razor:91). **DevTools** > Application > Local storage: key `apexpost.accessToken` = the raw JWT, readable by any script on the page. SonarQube: not detected | 0 hits; after a new sign-in Local storage stays **empty** (token only in server memory + encrypted session storage). **Finding of the re-test**: the copy written by the vulnerable version was still in the browser after the fix, until it was deleted by hand. A real fix must also remove copies already stored on users' machines (for example a one-time `localStorage.removeItem` at start-up) and treat those tokens as leaked (15-minute lifetime; rotate the signing key if needed) | `a2-storage-before.png`, `a2-storage-after.png` |
| D-4 | Hard-coded secrets: JWT signing secret + DB password | `fc8ff06` / `04aa5a7` | **SonarQube**: S6418 "DevelopmentSigningSecret detected" (**Blocker**, JwtSettings.cs:17), secrets:S6703 "database password" (**Blocker**, secrets analyzer, ReportingDefaults.cs:11), S2068 "password detected" (ReportingDefaults.cs:10) -> **quality gate ERROR: 2 Blocker severity issues on new code** (limit 0). **Week 5 unit test** `In_Development_a_missing_signing_key_gives_a_random_key_for_this_run` **failed**. Code search: 3 hits | Test passes, 0 hits, the 3 issues are closed, gate OK | `a2-sonar-gate-failed.png`, `a2-sonar-new-issues.png`, `sonar/demo-2-vulnerable/issues.json` |

**SonarQube scans** (separate project `ApexPost-VulnDemo`, quality gate `ApexPost Gate`, new code = "Previous version", `-NoScm`
because the demo commits are older than the first scan, so new code is found by comparing with the previous analysis):

| Scan | Commit | Quality gate | Open issues | Vulnerabilities / security rating | New-code issues | Unit tests |
|---|---|---|---|---|---|---|
| `demo-1-clean` | `5ecd0f9` | OK (first analysis, reference) | 15 | 1 / C | - | passed |
| `demo-2-vulnerable` | `fc8ff06` | **ERROR** (Blocker issues 2 > 0) | 20 | **5 / E** | **5**: S6418, secrets:S6703, S2077, S2068, EF1002 | **1 failed** |
| `demo-3-fixed` | branch tip | **OK** | 15 | 1 / C | 0 | passed |

Notes from the runs:

* SonarQube 26.11 (MQR mode) reports S2077, S2068 and S6418 as **Vulnerability issues, not security hotspots**: all three demo
  scans show 0 hotspots although the rules fired. "0 hotspots" in the main project (SEC-17) is therefore not a sign that the
  security rules were off.
* Coverage on new code was 11.1 % (vulnerable) and 25.0 % (fixed), yet the condition is OK: SonarQube ignores the coverage and
  duplication conditions when new code has fewer than 20 lines ("Some quality gate conditions on New Code were ignored because of
  the small number of New Lines", `a2-sonar-gate-failed.png`). The gate failed on what matters here, the Blocker issues.
* The 15 issues of the clean and the fixed scan are older than the demo: 12 x S6967 and 1 x S2245 (closed in the main project as
  False Positive / Accepted, SEC-14, SEC-15; a new project does not inherit those decisions) and 2 Web issues in Playwright's
  `node_modules` (git-ignored, local on the VM). `scripts/sonar-scan.ps1` now excludes `**/node_modules/**`.
* XSS and insecure storage are not found by SonarQube Community; the code search, the browser and the CSP did. That is why the
  task asks for at least two tools.
* Lesson recorded for D-4: deleting a secret from the code does not remove it from Git history; a real leak also needs
  **rotation**. All values on the demo branch are fictional and protect nothing; the JWTs visible in the screenshots are
  15-minute tokens for fictional local users and have expired.

## 4. Burp testing (A3)

Run on the lab VM on 2026-12-14 with Burp Suite Community 2026.11.3 (temporary project, Proxy listener 127.0.0.1:8080, Burp's own
browser for the Web app). API at `https://localhost:7241`, Web at `https://localhost:7141`, Admin at `https://localhost:7341`.
**Only these local applications were tested.** Tokens come from `POST /api/v2/auth/token` (admin / courier007 / courier008) in
Repeater; Decoder reads and changes the JWT payload; Proxy > HTTP history shows the Web sign-in and its cookies.

**Before** = `week6-baseline` (`ad85572`, the code before Week 6). **After** = `week6-security-admin`. Every case was also sent by
`scripts/security-smoke.ps1` (plain HTTP, same requests): `docs/week6/a3-security-smoke-before.md` (10:53, **11 PASS, 3 FAIL**) and
`a3-security-smoke-after.md` (14:42, **15 PASS, 0 FAIL**; B-04 and B-12 are checked by hand).

| # | Area | Request | Expected | Before | After (Burp + script) | Result | Evidence |
|---|---|---|---|---|---|---|---|
| B-01 | Auth: missing JWT | `GET /api/v2/shipments/APX-10000001` without `Authorization` | 401, `WWW-Authenticate: Bearer` | 401 | 401, `WWW-Authenticate: Bearer` (seen in Burp too while a header was mistyped: a request without a usable `Bearer` token gets no `error=`) | PASS | smoke reports |
| B-02 | Auth: tampered JWT | courier008 token; Decoder: payload `{"sub":"courier008","role":"Courier","courierId":"courier-008",...}` -> `"role":"Admin"`, Base64, sent with the old header and signature | 401 `invalid_token` | 401 | **401** `Bearer error="invalid_token", error_description="The signature key was not found"`: changing one claim breaks the signature | PASS | `a3-02-decoder.png`, `a3-02-tampered-jwt.png` |
| B-03 | Auth: `alg:none` | header `{"alg":"none"}`, no signature | 401 | 401 | 401 `invalid_token` "The signature is invalid" | PASS | smoke reports |
| B-04 | Auth: expired JWT | the courier008 token from 12:09, sent again at 12:28 (lifetime 15 min) | 401 "The token expired" | - | **401** `error="invalid_token", error_description="The token expired at '12/14/2026 06:54:05'"` (UTC) | PASS | `a3-04-expired-token.png` |
| B-05 | Partner key missing | `GET /api/v2/partner/shipments/APX-10000001` without `X-Api-Key` | 401 | 401 | 401 | PASS | smoke reports |
| B-06 | Partner key wrong | same with a wrong `X-Api-Key` | 401 | 401 | 401 | PASS | smoke reports |
| B-07 | **IDOR**: another courier's scans | courier008 token, `GET /api/v2/shipments/APX-10000004/scans` (scans recorded by courier007) | only courier008's own scans | **FAIL: 200 with 3 scans of courier-007** | **200 `[]`** for courier008; courier007 gets its 4 own scans; admin gets all 4 | **Fixed (SEC-05, `1ab8b8a`)** | `a3-07-idor-after.png`, smoke reports; old code: `a4-1-courier008-sees-007.png` and the debugger screenshots of DEBUGGING-LOG.md investigation 1 (note 1) |
| B-08 | IDOR: upload for another courier | courier007 token, body `"courierId":"courier-008"` | 403 | 403 | 403 | PASS | smoke reports |
| B-09 | Role escalation | courier007 token, `DELETE /api/v2/shipments/APX-10000001` (and `POST /api/v2/shipments`) | 403 | 403 / 403 | **403** problem+json (token valid, role not allowed) | PASS | `a3-09-role-escalation.png` |
| B-10 | SQL injection (filter) | courier007 token, `GET /api/v2/shipments?city=%27%20OR%201%3D1--`; `city=x'; WAITFOR DELAY '0:0:5'--` | 200, 0 items, no delay | 200, 0 items, 0.02 s | **200** `{"items":[],"page":1,"pageSize":20,"totalCount":0}`; WAITFOR answered in 0.03 s (EF Core parameter) | PASS | `a3-10-sqli-filter.png` |
| B-11 | SQL injection (body) | `POST /api/v2/shipments`, `"recipientName":"x'); DROP TABLE Parcels;--"` | 201 stored as text; table intact | 201, stored as typed | 201, stored as typed, list still 200 | PASS | smoke reports |
| B-12 | Stored XSS (API -> Admin UI) | shipment with `"recipientName":"<script>alert(1)</script>"` (`APX-54557434`), opened in the Admin panel | shown as text, no script | - | the name is shown as text, no alert (Razor encodes output) | PASS | `a3-12-xss-admin.png` |
| B-13 | XSS (error message) | `GET /api/v2/shipments/<script>` | 404 problem+json, payload not reflected | 404, not reflected | 404 problem+json, not reflected | PASS | smoke reports |
| B-14 | **Headers: API** | any API response | CSP, nosniff, DENY, no-store; HSTS outside Development | **FAIL: no security header at all** | `Content-Security-Policy: default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'`, `X-Content-Type-Options: nosniff`, `X-Frame-Options: DENY`, `Cache-Control: no-store`, `Referrer-Policy: no-referrer` | **Fixed (SEC-04, `0803c71`)** | `a3-07-idor-after.png` (response headers), smoke reports; HSTS: note 2 |
| B-15 | **Headers + cookies: Web** | Proxy history of the Web sign-in (`GET` and `POST /Account/Login`) | CSP, nosniff, DENY; every cookie `Secure; HttpOnly; SameSite=Strict` | (Web not started) | Headers OK (CSP `default-src 'self' ...`, nosniff, DENY, `Referrer-Policy`, `Permissions-Policy`); `.ApexPost.Auth` and `.ApexPost.Antiforgery` hardened. **Found:** the TempData cookie `.AspNetCore.Mvc.CookieTempDataProvider` had only `samesite=lax; httponly`, **no `Secure`**. Re-test after the fix: `.ApexPost.TempData=...; secure; samesite=strict; httponly` | **Fixed (SEC-19, `15baf26`)** | `a3-15-web-cookies-before.png`, `a3-15-web-cookies-after.png`, smoke report (after) |
| B-16 | Rate limit | wrong sign-ins in a row (after 3 good ones) | 429 after 10 sign-ins a minute | 429 at attempt 8 | 429 at attempt 8 (4 in the first after run, which came right after `week6-run.ps1`'s sign-ins) | PASS | smoke reports |
| B-17 | Trace header | `traceparent: 00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01` | `X-Correlation-Id` = the trace id | no `X-Correlation-Id` (the header came with Week 6's A5 work; not a vulnerability) | `X-Correlation-Id: 0af7651916cd43dd8448eb211c80319c` | PASS | smoke reports, OBSERVABILITY.md |

Notes:

1. **B-07 on the old code.** The first `a3-07-idor-before.png` was taken with the **admin** token (decoding its payload gives
   `"role":"Admin"`), and an admin may read every scan, so it proved nothing and was removed. The IDOR on the old code is shown by
   the smoke test (`before`: courier008 sees 3 scans of courier-007) and, on 2026-12-14, by the same request sent as courier008
   from PowerShell while `week6-baseline` ran under the debugger: **5 scans, all of courier-007** (`a4-1-courier008-sees-007.png`;
   two more had been uploaded since the smoke run), caught by a conditional breakpoint and a tracepoint (DEBUGGING-LOG.md,
   investigation 1). Lesson: in an authorization test, check **whose** token you send.
2. **HSTS.** ASP.NET Core never sends `Strict-Transport-Security` to `localhost` and the apps send it only outside Development,
   so Burp on the lab VM cannot show it. `SecurityHeadersTests.OutsideDevelopment_HstsIsSent` runs the API as Production on another
   host name and checks `max-age=31536000; includeSubDomains`.
3. **B-15 and the script.** The first `after` run (11:57) passed B-15 although the TempData cookie had no `Secure`: the script checked
   the joined `Set-Cookie` text, and the antiforgery cookie's `secure` was enough. Burp's Proxy history showed the gap; the script now
   checks every cookie on its own, and `AuthenticationTests.Every_cookie_of_the_login_page_and_the_login_is_secure_httponly_and_samesite_strict`
   covers it in the test suite (453 tests green on 15 Dec 2026).
4. **Retry-After.** The 429 answer carries no `Retry-After` header. Not a vulnerability (the limit works); noted as a possible
   improvement so that clients know when to try again.

Burp tools used: **Repeater** (B-02, B-04, B-07, B-09, B-10), **Decoder** (B-02), **Proxy > HTTP history** with Burp's browser (B-15).
