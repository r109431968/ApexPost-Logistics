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
| SEC-01 | Review + `dotnet list package` | Vulnerable dependencies | `Directory.Build.props` (`<NuGetAudit>false</NuGetAudit>`) | Medium | **Fixed** | `0803c71` | The NuGet audit was switched off, so a package with a known CVE would have built silently. Now on for all packages (transitive too); high/critical advisories fail the build, low/moderate stay visible as warnings. Result of the scan: **(to fill from `docs/week6/sast/*-vulnerable-packages.txt`)**. |
| SEC-02 | Review (+ Sonar S2077 if raised) | SQL injection | `Infrastructure/Persistence/Sql/Reporting/SqlReportService.cs` (4x `SqlQueryRaw`), `Infrastructure/Persistence/Repositories/Repositories.cs:169` | - | **Not vulnerable (reviewed)** | - | The SQL text is a constant; every value goes in as a typed `SqlParameter` (`@FromUtc`, `@BranchCode`, `@Count`, ...). Nothing a user sends is concatenated into SQL. EF Core LINQ queries are parameterised by EF. |
| SEC-03 | Sonar S2077 (expected) | SQL injection | `ApexPost.Api.IntegrationTests/ApiFactory.cs:69`, `ApexPost.IntegrationTests/Support/ApexFactory.cs:127`, `ApexPost.Specs/Support/SpecsApiFactory.cs:54` | Low | **False positive** (to confirm in Sonar) | - | Test-only `DROP DATABASE [<name>]`; the name is generated in the class (`ApexPostDb_ApiTest_` + a GUID), never input. A database name cannot be a parameter in T-SQL. Marked "Safe" in Sonar with this reason. |
| SEC-04 | **Burp** (A3, headers) | Missing security headers | `ApexPost.Api/Program.cs` | Medium | **Fixed** | `0803c71` | The API sent no CSP, `X-Content-Type-Options`, `X-Frame-Options` or `Cache-Control`. `SecurityHeadersMiddleware` adds them to every response (also 401/404/500); token responses are `no-store`. Tests: `SecurityHeadersTests` (6). Re-test in Burp: **(screenshot a3-headers-after.png)**. |
| SEC-05 | **Burp** (A3, IDOR) | Broken access control | `ApexPost.Api/Controllers/V2/ScansV2Controller.cs` (`List`), `Controllers/ScansController.cs` (`List`) | High | **Fixed** | `1ab8b8a` | courier008 could read courier007's scans (and recipients' signature names) by changing the tracking number in `GET /api/v2/shipments/{tracking}/scans`. Now a courier only gets the scans they recorded; an admin gets all. Tests: `ScanAuthorizationTests` (3). |
| SEC-06 | Review | XSS | `ApexPost.Web/Views/**`, `ApexPost.Admin/Components/**`, API error responses | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | No `Html.Raw`, no `MarkupString`; Razor encodes all output; the API writes errors as JSON (`application/problem+json`, encoded by System.Text.Json); CSP `script-src 'self'` on Web and Admin as a second layer. |
| SEC-07 | Review | Insecure storage | `ApexPost.Courier/Services/SecureStorageTokenStore.cs`, `ApexPost.Admin/Auth/*` | - | **No instance** -> demo on `week6-vuln-demo` | (demo) | Courier token: MAUI `SecureStorage` (Keystore / Keychain / DPAPI). Admin token: only in server memory + Data Protection-encrypted tab storage. Passwords: PBKDF2 (600 000 iterations) in the Web app. |
| SEC-08 | Review + masking tests | Sensitive data in logs | `ApexPost.Observability/Masking/*` | Medium | **Prevented** | `9666124` | Tokens, passwords, API keys and recipient data are masked by a destructuring policy and an enricher on every logger (OBSERVABILITY.md section 3). Tests: `SensitiveDataMaskingTests`. |
| SEC-09 | Review + Git history scan | Hard-coded secrets | `appsettings*.json`, all `*.cs`, full history (`git log -p --all`) | - | **No real secret** -> demo on `week6-vuln-demo` | - | Connection string, JWT signing key, demo password and partner key come from user-secrets / environment (`scripts/set-dev-secrets.ps1`). The history scan found only placeholders. Test factories use fictional test-only values (`Test-Passw0rd-2026!`, `test-only-signing-key-...`) that exist nowhere else (accepted, see SEC-10). |
| SEC-10 | Sonar S2068/S6418 (if raised) | Hard-coded credentials | test factories (`ApiFactory.cs:23,25`, `ApexFactory.cs:24-25`, `SpecsApiFactory.cs:15-16`) | Low | **Accepted risk / false positive** (to confirm) | - | Fictional values for in-memory test hosts; they protect nothing real and are never used by a running environment. |
| SEC-11 | Sonar S4830 (expected) | Certificate validation | `ApexPost.Client.Demo/Program.cs` | Low | **Safe (reviewed)** | - | Accepts the ASP.NET Core development certificate only in `#if DEBUG` and only for loopback addresses; never in a Release build. |
| SEC-12 | Review | Session after sign-out | `ApexPost.Admin` / API JWT | Low | **Accepted risk** | - | JWTs are stateless: a copied token stays valid until it expires. Kept small by the 15-minute lifetime; the Admin panel never exposes the token to the browser. |
| SEC-13 | Review | Open redirect | `ApexPost.Admin/Services/LocalReturnUrl.cs` | - | **Prevented** | `cd50e79` | `?returnUrl=` only accepts local paths. Tests: `LocalReturnUrlTests`. |
| SEC-1x | SonarQube | **(to fill)** every Critical/Blocker issue and every hotspot from the baseline | | | | | |

## 3. Demonstrations on `week6-vuln-demo` (never merged)

**(to add)** For each category without a real instance (XSS, insecure storage, hard-coded secret; SQL injection is shown too), the
branch has one clearly labelled vulnerable commit, the scan or test that catches it, and the fix commit.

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
