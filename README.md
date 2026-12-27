# ApexPost Counter Platform (Weeks 7–9: the ApexPost Branch App, .NET MAUI)

Repository: <https://github.com/r109431968/ApexPost-Logistics>

ASP.NET Core MVC application (.NET 10, C# 14) for ApexPost branches: retail sales, parcel and letter shipping,
money orders and identity verification from one counter. Data lives in **SQL Server** (Entity Framework Core 10) behind the same
application interfaces that Week 2 used for JSON files, so the business rules did not change.

* Design, ER diagram and architecture: [DESIGN.md](DESIGN.md)
* Decisions (9 records): [docs/adr](docs/adr)
* Index, execution-plan and N+1 evidence: [PERFORMANCE.md](PERFORMANCE.md)
* Reporting SQL, transaction/blocking demos, stored procedures, performance and least-privilege scripts: [sql](sql)
* Idempotent migration script: [database/migrations-idempotent.sql](database/migrations-idempotent.sql)
* A sample of the audit log: [AUDIT-SAMPLE.json](AUDIT-SAMPLE.json)

## Solution layout

|Project|Purpose|
|-|-|
|`ApexPost.Domain`|Entities, value objects (Money, Weight, Address, BranchCode, Sku, IdentityVerification), enums, rules, events. No dependencies.|
|`ApexPost.Application`|Use cases (checkout, reversal, reports, login, staff, price revision...), interfaces (ports) including `IRepository` and `IUnitOfWork`, specifications, validation, extension members.|
|`ApexPost.Infrastructure`|EF Core `ApexPostDbContext`, entity configurations, migrations, repositories, `UnitOfWork`, stored-procedure services, SQL audit and credential stores, seeding, cache, simulated courier.|
|`ApexPost.Web`|MVC controllers and views, middleware, filters, composition root (`Program.cs`).|
|`ApexPost.Api`|Week 4 REST API for shipments and scans (`/api/shipments`), built on the same database, unit of work and services. See [API-NOTES.md](API-NOTES.md). Run: `dotnet run --project ApexPost.Api`.|
|`ApexPost.Observability`|Week 6: shared Serilog (structured logs, masking of secrets and personal data) and OpenTelemetry setup for Api, Web and Admin. See [OBSERVABILITY.md](OBSERVABILITY.md).|
|`ApexPost.Admin`|Week 6: Blazor admin panel (Interactive Server). Its only backend is ApexPost.Api, through the typed client. See [ADMIN-PANEL.md](ADMIN-PANEL.md).|
|`ApexPost.Admin.Tests`|Week 6: tests of the admin panel's own logic (return URL, token, session expiry, error translation).|
|`ApexPost.Branch`|Weeks 7–8: .NET MAUI app for branch staff (Android and Windows) on the live API through the typed client. See [MAUI-DESIGN.md](MAUI-DESIGN.md) and [Weeks 7–8](#weeks-78-apexpost-branch-app-net-maui) below.|
|`ApexPost.UnitTests`|xUnit tests with in-memory fakes and a spy unit of work (business rules, pricing, tax, price revision, cache, courier).|
|`ApexPost.IntegrationTests`|`WebApplicationFactory` tests against a **disposable SQL Server test database** (pipeline, security, audit, seeding, transactions, concurrency, N+1, stored procedures).|

## Run it

Needs the .NET 10 SDK, SQL Server **LocalDB** (installed with Visual Studio) and a trusted HTTPS development certificate
(`dotnet dev-certs https --trust`, once). `dotnet tool install --global dotnet-ef` once, if you want to run migrations by hand.

1. **Set the secrets** (they are never stored in the repository). Run `setup-secrets.bat`, or by hand:

   ```bat
   dotnet user-secrets set "ConnectionStrings:ApexPostDb" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True;TrustServerCertificate=True" --project ApexPost.Web
   dotnet user-secrets set "Seed:DemoPassword" "<a password with at least 12 characters>" --project ApexPost.Web
   dotnet user-secrets set "Integration:ApiKeys:CourierPartner" "<a long random key>" --project ApexPost.Web
   ```

   The connection string uses Windows authentication, so it contains no password.

2. **Start the web app**:

   ```bat
   dotnet run --project ApexPost.Web --launch-profile https
   ```

   Open https://localhost:7141. In Development the app applies the migrations (`Database:ApplyMigrationsOnStartup`) and fills an empty database with
   6 branches, 26 staff, 30+ products, 10 zones and 240 transactions. To start from scratch: `dotnet ef database drop --project ApexPost.Infrastructure --startup-project ApexPost.Web`, then run the app again.

3. **Migrations by hand** (optional):

   ```bat
   dotnet ef database update --project ApexPost.Infrastructure --startup-project ApexPost.Web
   dotnet ef migrations script --idempotent --project ApexPost.Infrastructure --startup-project ApexPost.Web --output database/migrations-idempotent.sql
   ```

   Production uses the idempotent script; the application never calls `EnsureCreated`.

4. **Tests**: `dotnet test ApexPost.slnx`. The integration tests create `ApexPostDb_Test_<guid>` on LocalDB, fill it through the real migrations and seeder, and drop it afterwards
   (set `APEXPOST_TEST_SERVER` to use another SQL Server with Windows authentication). They never touch `ApexPostDb`.

   **Week 2 business-rule tests.** The Week 2 domain and service tests run against the same rules as before. Compared with the Week 2 branch
   the only edit to an existing business-rule test is one argument in `MoneyOrderVerificationTests` (`AttachVerificationAsync` no longer takes
   a `VerificationResult`, because the system now decides the result, so a clerk cannot force a pass). The file-store tests in
   `InfrastructureTests` were removed with the JSON repositories they tested; SQL Server persistence is covered by `SqlPersistenceTests` instead.
   The new tests are additions: `CommitCountTests` (one commit or none), `ConcurrencyHttpTests` (stock conflict gives HTTP 409), and the SQL tests.

5. **Windows program (.exe)**: `publish.bat` creates `publish\ApexPost.Web.exe`; `run-published.bat` starts it (set the connection string as an environment variable `ConnectionStrings__ApexPostDb`).

## Demo accounts

Every seeded account uses the demo password you set in step 1.

|Role|Email|Home branch|Can do|
|-|-|-|-|
|Counter Clerk|`clerk1.br001@apexpost.test`|BR001|Sell, ship, money orders, identity checks at BR001|
|Branch Manager|`manager.br001@apexpost.test`|BR001|Everything a clerk does, plus void, refund, stock adjustment, reports|
|Auditor|`auditor1@apexpost.test`|BR001|Read-only: reports for all branches, money order audit view, audit log|
|Administrator|`admin1@apexpost.test`|BR001|Staff and branch administration, audit log, reports. Does not process sales|
|Inactive clerk|`clerk4.br002@apexpost.test`|BR002|Cannot sign in (demonstrates the inactive-staff rule)|
|Manager of a closed branch|`manager.br006@apexpost.test`|BR006|Branch BR006 is closed, so it cannot accept transactions|

Other branches follow the same pattern: `manager.br002`, `clerk2.br003`, and so on (BR001 to BR005).

## Features

* Branches with counters, opening hours and open/closed status; staff add, update, deactivate.
* Retail catalogue with per-branch stock (never negative); stock adjustment with a reason (stored procedure `usp_AdjustStock`, with history); category price revision for administrators (one set-based update per product, one transaction).
* Counter transaction (basket) mixing retail items, shipping and money orders; payment; Open, Paid, Voided, Refunded.
* Shipping price from zone rate, weight band and service level; weight limits per service level.
* Money orders with identity verification above a configurable threshold; only the last four characters of the document are stored.
* Void and refund (Branch Manager and a reason); stock returns on reversal.
* Four reports (daily sales and low stock run as stored procedures): daily sales split retail/services, low stock, shipping volume by zone and level, money orders and verifications (auditor view).
* Simulated notifications for low stock, high-value money orders and every void or refund.
* Security and observability: Problem Details errors, correlation ID, request timing, maintenance mode, security headers, HTTPS and HSTS, API key, IP allowlist, cookie authentication with claims and policies, antiforgery, rate limiting, CORS, `/health`.
* Action filters: audit (written to the `AuditEntries` table), validation, performance, domain exception, branch access.
* Errors as Problem Details: concurrency and duplicate value are 409, not found is 404, business rule violation is 400.
* * Identity verification is decided by a simulated verification service, not by the clerk. In the demo, a document number starting with `FAIL` is rejected, one starting with `PEND` stays pending, and any other number passes.

## Sample requests (Postman or curl)

Integration endpoint for courier partners (needs the API key you stored in step 1, and a client address on the allowlist):

```bat
curl -k https://localhost:7141/integration/parcel-status/APX123456 -H "X-Api-Key: <your key>" -H "X-Correlation-Id: demo-001"
```

|Request|Expected|
|-|-|
|Same call without `X-Api-Key`|`401` Problem Details|
|Same call with a wrong key|`401`|
|API key not configured at all|`500`|
|From an address not in `Security:IntegrationAllowedIps`|`403`|
|`/integration/parcel-status/SLOW0001`|`504` (courier timeout)|
|`/integration/parcel-status/FAIL0001`|`502` (courier failure)|
|More than 30 calls a minute with one key|`429` with `Retry-After`|
|`GET /health`|`200 Healthy` (also while maintenance mode is on)|
|Sixth login attempt within a minute from one address|`429`|

Maintenance mode: set `"Maintenance": { "Enabled": true }` in `appsettings.json` (it reloads without a restart);
every page returns `503` with `Retry-After`, `/health` stays available.

## Configuration

All business and security settings are in `ApexPost.Web/appsettings.json`: weight limits, price multipliers, tax rates,
money order thresholds and fee, low-stock threshold, courier timeout and concurrency, cache lifetime, IP allowlists,
approved CORS origin, rate limits and the slow-action threshold. Secrets (connection string, demo password, API keys) come from
user-secrets or environment variables only.

## Evidence for assessment

* Screenshots of each role's screens and the test run: `docs/Screenshots/`; the blocking demo: `docs/Screenshots/blocking-session.png`.
* `AUDIT-SAMPLE.json` is a real export from `/Audit/Export`.
* Reporting SQL, demos and procedures: `sql/01` to `sql/07`; performance workloads `sql/08` to `sql/10`; least privilege `sql/11`.
* Execution-plan and timing evidence: [PERFORMANCE.md](PERFORMANCE.md).
* The Week 2 measurements (cache, `Task.WhenAll`, `SemaphoreSlim`) are in `DESIGN.md`, section 8, produced by `ApexPost.UnitTests/Measurements/MeasurementTests.cs`.

## ApexPost.Api: OpenAPI, Swagger UI and versioning (Week 4, Part C)

Run `dotnet run --project ApexPost.Api` (Development), then open:

* `https://localhost:7241/swagger`: interactive documentation with a dropdown for **v2** and **v1 (deprecated)**
* `https://localhost:7241/openapi/v1.json` and `https://localhost:7241/openapi/v2.json`: the OpenAPI documents

### OpenAPI specification, the .NET generator and Swagger UI: three different things

| | What it is | In this project |
|---|---|---|
| **OpenAPI specification** | A standard, language-neutral file format (JSON) that describes an HTTP API: paths, parameters, request and response shapes, status codes. It is a *description*, not code | `/openapi/v1.json` and `/openapi/v2.json`, also saved in `/contracts` |
| **Built-in .NET generator** | The code that *writes* that description by reading our controllers, attributes (`[ProducesResponseType]`, `[Tags]`, `[EndpointSummary]`), XML comments and API version groups | `Microsoft.AspNetCore.OpenApi`: `AddOpenApi("v1")`, `AddOpenApi("v2")` and `MapOpenApi()` |
| **Swagger UI** | A web page that *reads* an OpenAPI document and shows it as browsable documentation with a "Try it out" button. It does not create the document | The Swagger UI script, shown at `/swagger` by a small page in `ApexPost.Api/Composition/SwaggerPage.cs`, with buttons for **v2** and **v1 (deprecated)** that load the two documents above (see the note below) |

Only one generator runs. We deliberately did not add the full Swashbuckle generator (`AddSwaggerGen`): it would build a second,
slightly different document from the same controllers. Swashbuckle is used here for its UI package only.

**Note on how `/swagger` is served (changed in Part D).** After Part D every endpoint needs a signed-in user (a fallback authorization policy, secure by default). The UI middleware of the Swashbuckle package was answered with `401` by that rule, so the page itself could not be opened. The page is therefore served by one anonymous endpoint (`MapGet("/swagger")`, Development only) that loads the same Swagger UI script and the two OpenAPI documents from the same address. The page is only HTML and script: every call made from it is still checked, so use its **Authorize** button with a token from `POST /api/v2/auth/token`. The `Swashbuckle.AspNetCore.SwaggerUI` package reference is kept; no second document generator is added. The embedded Swagger UI version reads OpenAPI 3.0.0 to 3.0.3, so the page lowers the `openapi` field of the 3.0.4 document to 3.0.3 in the browser (the document served by the API is not changed).
The documents and Swagger UI are mapped in Development only. Hiding them is not security: the endpoints themselves are exactly
as reachable as before, and real protection (authentication) comes in Part D.

### Versions

`/api/v1/...` (deprecated) and `/api/v2/...` are described in [VERSIONING.md](VERSIONING.md); every endpoint, status code and route name is in
[API-NOTES.md](API-NOTES.md).

### Generated client and console consumer

```
dotnet run --project ApexPost.Api                       # terminal 1
.\scripts\export-contracts.ps1                          # saves contracts/v1.json and contracts/v2.json
.\scripts\generate-client.ps1                           # NSwag: contracts/v2.json -> ApexPost.Client/Generated/ApexPostClient.g.cs
dotnet run --project ApexPost.Client.Demo                # creates, fetches, uploads two scans, handles a 404
```

The generated file is never edited by hand. Extra code goes into partial classes or wrappers (`ApexPostClientExtensions.cs`).

## ApexPost.Api: security (Part D)

Every endpoint except the sign-in needs a JWT; roles are `Courier` and `Admin`; a courier can upload scans only under their own `courierId` (403 otherwise); partners read `GET /api/v2/partner/shipments/{trackingNumber}` with an `X-Api-Key`. HTTPS redirection and HSTS are on, and the OpenAPI documents declare the Bearer and ApiKey schemes. Secrets are never committed: run `.\scripts\set-dev-secrets.ps1` once. See [SECURITY.md](SECURITY.md) for the rules, the OAuth 2.0 flows, why API keys are weaker, and TLS.

## ApexPost.Courier: the courier app (Week 4, Part D)

A .NET MAUI app for couriers (Windows and Android). It signs in with the API, records scans in the local Couchbase Lite store (works offline) and sends them in batches of 20 when the server can be reached. Screens: Login, New Scan, Pending Scans, Sync Status. A banner "Server unavailable – working offline" shows when the circuit breaker is open. The code that does not need MAUI is in `ApexPost.Courier.Core` (typed API client, token handler, retry / circuit breaker / timeouts, sync) and has its own tests (`ApexPost.Courier.Core.Tests`). See [RESILIENCE.md](RESILIENCE.md) and [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md).

Run it (two terminals; the courier password is the `Auth:DemoPassword` secret, see `scripts/set-dev-secrets.ps1`):

```powershell
dotnet run --project ApexPost.Api --launch-profile https
dotnet run --project ApexPost.Courier -f net10.0-windows10.0.19041.0
```

The MAUI project is not in `ApexPost.slnx` on purpose: it needs the MAUI workload and the Android SDK. Build it with `dotnet build ApexPost.Courier -f net10.0-windows10.0.19041.0`. On the Android emulator the API is reached at `https://10.0.2.2:7241` (the Debug-only certificate exception is explained in SECURITY.md).

## Week 4 screenshots (Parts B to D)

Files in docs/week4: week4-swagger-v2.png, week4-swagger-v1-deprecated.png, week4-deprecation-sunset-header.png, week4-401.png, week4-403.png

## Testing (Week 5)

Strategy, risk map and test pyramid: [TESTING-STRATEGY.md](TESTING-STRATEGY.md). TDD history: [TDD-LOG.md](TDD-LOG.md). Copilot use: [COPILOT-LOG.md](COPILOT-LOG.md).

|Project|Level|What it proves|
|-|-|-|
|`ApexPost.UnitTests`|Unit (xUnit, Moq)|Business rules, pricing (TDD), validation, services with mocked dependencies|
|`ApexPost.Courier.Core.Tests`|Unit (fake `HttpMessageHandler`)|API client, retry, timeout, circuit breaker, cancellation|
|`ApexPost.Courier.Offline.Tests`|Unit and integration|Outbox decisions (Moq) and the embedded Couchbase Lite store|
|`ApexPost.IntegrationTests`|Integration (SQL Server)|Repositories, transactions, concurrency, the web pipeline|
|`ApexPost.Api.IntegrationTests`|Integration (API end to end)|Real JWT, 401 / 200 / 403, duplicate scan batch, real database|
|`ApexPost.Specs`|BDD (Reqnroll, Gherkin)|Shipment creation and scan sync as readable scenarios|

Run everything (needs the .NET 10 SDK and SQL Server LocalDB; no secrets are needed because tests use their own fictional configuration):

```powershell
dotnet test ApexPost.slnx
```

Run one level: `dotnet test ApexPost.UnitTests`, `dotnet test ApexPost.Api.IntegrationTests`, `dotnet test ApexPost.Specs`.
**Last full run (`dotnet test ApexPost.slnx`, 2026-11-15): 364 passed, 0 failed, 0 skipped.**

|Project|Passed|Failed|Skipped|
|-|-|-|-|
|`ApexPost.UnitTests`|177|0|0|
|`ApexPost.IntegrationTests`|73|0|0|
|`ApexPost.Courier.Offline.Tests`|48|0|0|
|`ApexPost.Courier.Core.Tests`|47|0|0|
|`ApexPost.Specs` (BDD)|15|0|0|
|`ApexPost.Api.IntegrationTests`|4|0|0|

The output of the last full run is in [docs/week5/test-run.log](docs/week5/test-run.log). Proof that the tests can fail: `scripts/prove-tests-can-fail.ps1` and `docs/week5/mutation-proof.log`.

## Week 6: security, quality, observability and the admin panel

| Document | Content |
|-|-|
| [QUALITY-REPORT.md](QUALITY-REPORT.md) | SonarQube baseline, quality gate, fixes, before/after |
| [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) | SAST findings table, remediation, Burp tests |
| [DEBUGGING-LOG.md](DEBUGGING-LOG.md) | three investigations (conditional breakpoints, Diagnostic Tools, memory dump) |
| [OBSERVABILITY.md](OBSERVABILITY.md) | logging conventions, what is never logged, traces and metrics |
| [ADMIN-PANEL.md](ADMIN-PANEL.md) | admin panel decisions, structure, error handling, token expiry |

Screenshots and scan output: [docs/week6](docs/week6). The mobile part of Week 6 is not part of this submission.

Two branches exist only for demonstrations and are **never merged**: `week6-vuln-demo` (A2: SQL injection, XSS, insecure storage
and hard-coded secrets planted, caught by the tools, then fixed; see VULN-DEMO.md on that branch) and `week6-debug-demo` (A4: a
planted allocation bug and memory leak for the Diagnostic Tools and dump investigations; see DEBUG-DEMO.md on that branch).

| Script | What it does |
|-|-|
| `scripts/week6-run.ps1` | Aspire dashboard + API + Admin + Web, demo traffic with a fixed `traceparent`, list of A5 screenshots (`-Stop` closes them) |
| `scripts/admin-screenshots.ps1` | Playwright (installed Edge, headless) walks through the Admin panel and saves `docs/week6/b-*.png` |
| `scripts/security-smoke.ps1` | the Burp plan B-01..B-17 as an automatic re-test, report `docs/week6/a3-security-smoke-<label>.md` |
| `scripts/sonar-scan.ps1` | SonarQube scan with coverage, exports the results to `docs/week6/sonar/<label>/` |
| `scripts/prove-tests-can-fail.ps1` | Week 5 mutation proof (`-LogPath` for the Week 6 copy) |

### Run the admin panel

```powershell
.\scripts\set-dev-secrets.ps1                                   # once: JWT signing key, demo password, partner key (user-secrets)
dotnet run --project ApexPost.Api   --launch-profile https       # https://localhost:7241
dotnet run --project ApexPost.Admin --launch-profile https       # https://localhost:7341  -> sign in as admin or courier007
```

### Telemetry dashboard (optional, for traces and metrics)

```powershell
docker run -d --name aspire-dashboard -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
docker logs aspire-dashboard        # open the http://localhost:18888/login?t=... link
```

The launch profiles send logs, traces and metrics to it (`OpenTelemetry__OtlpEndpoint`). Without the dashboard the apps run normally
and still log to the console and to `logs/*.json`.

### Tests (Week 6)

Same command as Week 5 (`dotnet test ApexPost.slnx`). **Last full run on the lab VM (15 Dec 2026, after the last code change):
453 passed, 0 failed, 0 skipped.**

|Project|Passed|New in Week 6|
|-|-|-|
|`ApexPost.UnitTests`|208|masking of sensitive data in logs (Serilog enricher and destructuring policy), user role in the request log|
|`ApexPost.IntegrationTests`|74|every cookie of the Web sign-in is Secure, HttpOnly, SameSite=Strict (Burp B-15)|
|`ApexPost.Courier.Offline.Tests`|48|-|
|`ApexPost.Courier.Core.Tests`|47|-|
|`ApexPost.Admin.Tests`|47|new project: token expiry, safe return URLs, API error translation, form model, flash messages, protection headers (SEC-18)|
|`ApexPost.Specs` (BDD)|15|-|
|`ApexPost.Api.IntegrationTests`|14|security headers (6), Swagger SRI (SEC-16), IDOR on scans (3)|

The Week 5 mutation proof still passes on the refactored code (6 of 6 mutations caught):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\prove-tests-can-fail.ps1 -LogPath docs\week6\a1-mutation-proof-after-refactor.txt
```

### SonarQube scan

Needs a SonarQube **user** token (`squ_...`, My Account > Security). Never commit it or paste it anywhere.

```powershell
$env:SONAR_TOKEN = '<SonarQube user token>'
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -Label baseline                  # on branch week6-baseline
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -Label after-1 -Version after    # on week6-security-admin
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -Label after                     # after the refactor
powershell -ExecutionPolicy Bypass -File .\scripts\sonar-scan.ps1 -Label final -Version after      # last scan
```

`-Version after` keeps the SonarQube new-code period at "everything since the baseline"; `-Label` only names the evidence folder
`docs/week6/sonar/<Label>/`.

### AI usage (Week 6)

Claude (Anthropic) was used to draft the Week 6 code (security headers, IDOR fix, NuGet audit setting, ApexPost.Observability,
the ApexPost.Admin panel and its tests, the refactors, the two demonstration branches) and the helper scripts (Sonar scan, run
script, Playwright screenshots, security re-test, vulnerability probe, debugging load and dump scripts), and the first drafts of
the Week 6 documents. Every change was reviewed, built and tested on the lab VM. I ran all scans, the Burp tests, the debugging
sessions and the measurements myself. Most screenshots were taken by hand; the Admin panel screens (`b-*.png`) were taken by the
Playwright script and the automatic security re-test (`a3-security-smoke-*.md`) was produced by a script, both run by me.
Claude also wrote the measured results into the documents from the output and screenshots of my runs, and cropped six
screenshots to remove other windows in the background. Commits written with AI help say so in their message ("AI-assisted").

## Weeks 7–8: ApexPost Branch App (.NET MAUI)

`ApexPost.Branch` is the app branch staff use on the ApexPost API: sign-in, dashboard, shipment list (search, status filter,
paging), details with scan history, create, edit, status change and delete. It runs on **Windows** and the **Android emulator**
and calls the API only through the Week 4 typed client (`ApexPost.Client`). Design, handlers, XAML, layouts, MVVM, navigation map,
screen → endpoint table, error handling and the API's limitations: **[MAUI-DESIGN.md](MAUI-DESIGN.md)**.
Screenshots: [docs/week7-8](docs/week7-8).

### What you need

* .NET 10 SDK, SQL Server LocalDB, the development certificate trusted once (`dotnet dev-certs https --trust`) and the API
  secrets set once (`scripts\set-dev-secrets.ps1`), as for the earlier weeks.
* The **.NET MAUI workload** (Visual Studio 2026: ".NET Multi-platform App UI development", or `dotnet workload install maui`).
* For Android: the Android SDK and an **Android emulator** (Visual Studio: Tools → Android → Android Device Manager).

`ApexPost.Branch` is part of `ApexPost.slnx`, as the brief asks, so `dotnet build ApexPost.slnx` and `dotnet test ApexPost.slnx`
now also build the MAUI project and need the MAUI workload and the Android SDK.
(The Week 4 courier app `ApexPost.Courier` is still outside the solution.)
**Last full run on the lab VM (20 Dec 2026, with `ApexPost.Branch` in the solution): `dotnet test ApexPost.slnx`, 453 passed,
0 failed, 0 skipped.** The brief puts automated tests for the app out of scope, so the count is the same as in Week 6.

### API base addresses (one place: `ApexPost.Branch/Services/ApiEndpoint.cs`)

| App runs on | Base address | Why |
|---|---|---|
| Windows | `https://localhost:7241/` | Same PC as the API; the development certificate is trusted. The API's normal `https` launch profile. |
| Android emulator | `http://10.0.2.2:5241/` | The emulator reaches the PC through `10.0.2.2` and does not trust the development certificate. **Development only**: the API runs with only its http URL, and only a Debug build of the app allows clear-text HTTP, and only to `10.0.2.2` (`Platforms/Android/Resources/xml/network_security_config.xml`). |

The address is chosen with `#if ANDROID` in that one file. Settings and the sign-in page show the address in use.

### 1. Start the API

For the **Windows** app (launch profile `https`, `https://localhost:7241` and `http://localhost:5241`):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1
```

For the **Android emulator** (Development, `http://localhost:5241` only):

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1 -Http
```

Why a separate http mode: the API's `https` profile also listens on `http://localhost:5241`, but `app.UseHttpsRedirection()`
redirects every http request to https, which the emulator cannot follow. With only the http URL the middleware finds no https
port and does not redirect. The script sets `ASPNETCORE_ENVIRONMENT=Development`; the API code is not changed.
Stop the API with **Ctrl+C** before switching modes. `-TokenMinutes 1` gives a one-minute token, to show "Session expired".

### 2. Run the app on Windows

```powershell
dotnet run --project ApexPost.Branch -f net10.0-windows10.0.19041.0
```

Or in Visual Studio: set `ApexPost.Branch` as start-up project, choose **Windows Machine**, press F5.

### 3. Run the app on the Android emulator

Start the emulator first (Android Device Manager), start the API with `-Http`, then:

```powershell
dotnet build ApexPost.Branch -t:Run -f net10.0-android
```

Or in Visual Studio: choose the emulator in the run list, press F5. Use a **Debug** build (only Debug allows HTTP to `10.0.2.2`).

### Accounts

The API's demo accounts `admin` (Admin: everything) and `courier007` / `courier008` (Courier: read and status change; create, edit
and delete give 403). Their password is the `Auth:DemoPassword` user secret of `ApexPost.Api`. To copy it to the clipboard without
showing it on the screen:

```powershell
((dotnet user-secrets list --project ApexPost.Api | Select-String "^Auth:DemoPassword = ").ToString() -split " = ",2)[1] | Set-Clipboard
```

The JWT is kept in memory only, for the session. If the API cannot be reached the app says "Can't reach the server" and offers
**Try again**; the details of unexpected errors go to `%TEMP%\ApexPost.Branch-errors.log` (no tokens or passwords).

### Week 7 in-memory mode

The Week 7 data service is still in the code. To run without the API, change the one line in `ApexPost.Branch/MauiProgram.cs`
(Week 9: the app uses dependency injection) to `services.AddSingleton<IShipmentDataService, InMemoryShipmentDataService>();`
(sample data, users `admin` / `courier007` / `courier008`, password `demo`, a fake value written in the code, not a secret).

### Screenshots (trainer's rule)

The trainer's rule from 19 Dec 2026 replaces "every screen on both platforms in both themes": **one Android screenshot** (any theme),
**one Windows screenshot in the light theme**, and **every other page on Windows in the dark theme**, plus the 400, 409, 403 and
session-expired cases. All were taken against the live API. List: [MAUI-DESIGN.md, section 12](MAUI-DESIGN.md#12-screenshots).

### AI usage (Weeks 7–8)

Tool: Claude (Anthropic). Used for: drafting the ApexPost.Branch code, the API start script and the first drafts of
MAUI-DESIGN.md and this README section. What I did and changed: I built, ran and tested every version on the lab VM against the
live API, took all screenshots, set the screenshot plan from the trainer's rule, and found the problems in testing that led to
fixes (start-up crash on Windows, text box colours, bottom bar highlight, form spacing, duplicate Status label, and delete
answered 415 on Android).

## Week 9: Branch Operations Toolkit

Week 9 adds seven device tools to `ApexPost.Branch`: **scan to find** (UC1), **counter intake** with photo and GPS (UC2),
**dispatch bag** batch scanning (UC3), **shipment label** with QR and Code 128 (UC4), **CSV bulk import** (UC5),
**nearest branch** (UC6) and the **end-of-day report** (UC7). The app also moved to CommunityToolkit.Mvvm, compiled bindings
everywhere (a binding without `x:DataType` fails the build), Shell routes with query parameters, and Light / Dark / System themes.
The API is unchanged. Design, route table, permission flows, Windows fallbacks and API gaps:
**[WEEK9-DESIGN.md](WEEK9-DESIGN.md)**. Decisions D1–D8: **DECISIONS.md** (my own work). Screenshots: [docs/week9](docs/week9).

### Allowed packages (the only ones added)

| Package | Version | For |
|---|---|---|
| CommunityToolkit.Mvvm | 8.4.2 | `[ObservableProperty]`, `[RelayCommand]` |
| CommunityToolkit.Maui | 16.0.0 | `EventToCommandBehavior`, converters, `FileSaver` |
| ZXing.Net.Maui.Controls | 0.10.4 | camera scanner and barcode/QR generator |

(`Microsoft.Maui.Controls` was raised to 10.0.130, which CommunityToolkit.Maui 16 needs.)

### Run on the Android emulator (camera and location)

1. Start the API for Android: `powershell -ExecutionPolicy Bypass -File .\scripts\week7-8-start-api.ps1 -Http`
2. Start the emulator, then install and open the app (Debug build):
   `dotnet build ApexPost.Branch -t:Install -f net10.0-android`, then
   `adb shell monkey -p com.apexpost.branch -c android.intent.category.LAUNCHER 1` (or F5 in Visual Studio).
3. **Location**: emulator **⋯ (Extended controls) → Location**, put the pin in Pune (for example 18.5204, 73.8567) and press
   **Set location**. Without this the emulator reports its default position and the branches are far away.
4. **Camera**: the emulator's back camera shows a virtual scene. To scan a real label, set the AVD's back camera property
   `hw.camera.back` to `webcam0` (Android Device Manager → Edit), or use a real phone.

### Run on a real Android phone (USB)

1. Phone: Settings → About phone → tap **Build number** 7 times; then Developer options → **USB debugging** on. Connect the USB
   cable and allow the PC. Check with `adb devices`.
2. Start the API with `-Http` (as above), then let the phone reach it through the cable (the API stays on localhost):
   `adb reverse tcp:5241 tcp:5241`
3. Install and open the app as above (`-t:Install`, then the `adb shell monkey …` line).
4. On the sign-in page tap **Server address** and enter `http://127.0.0.1:5241`, then sign in. (Debug builds allow plain HTTP only
   to `10.0.2.2`, `127.0.0.1` and `localhost`.) Run `adb reverse` again after reconnecting the cable.

Permissions are asked when a feature needs them: camera when the scanner opens or a photo is taken, location on
**Mark received here** and on the branch finder. To test "denied permanently" again, reset the app's permissions:
`adb shell pm revoke com.apexpost.branch android.permission.CAMERA` and
`adb shell pm clear-permission-flags com.apexpost.branch android.permission.CAMERA user-set user-fixed`
(the same with `android.permission.ACCESS_FINE_LOCATION` and `ACCESS_COARSE_LOCATION`).

### Phone build with sample data (when the phone cannot reach the API)

The lab VM is remote, so a real phone cannot reach the API on it. For the phone tests (camera, GPS, personal evidence,
measurements) the app can be built with the Week 7 sample data inside it (APX-10000001 to APX-10000006 match the API's
development data, so labels printed from the Windows app scan as existing shipments):

```powershell
dotnet build ApexPost.Branch -f net10.0-android -p:BranchSampleData=true -p:EmbedAssembliesIntoApk=true
```

The APK is `ApexPost.Branch\bin\Debug\net10.0-android\com.apexpost.branch-Signed.apk`; copy it to the phone and install it.
Sign in with `admin` and the sample password `demo` (a fake value written in the code). The sign-in page shows
"Sample data on this device (no API)". Screenshots taken with this build are marked as such in docs/week9.

### What works on Windows

| Feature | Windows |
|---|---|
| Scanner (UC1, UC3, intake label check) | no camera scanning (ZXing has no Windows camera support): the scanner page says so and offers **manual entry**, which runs the same checks |
| Intake photo (UC2) | **Choose a photo file** instead of the camera, with the same size and quality settings |
| GPS (UC2, UC6) | works when Windows location is on; otherwise the message explains it, intake saves without a location and the branch list is sorted by name |
| Label (UC4), CSV import (UC5), day report (UC7) | work the same (Windows file dialogs) |
| Settings, themes, navigation | the same as Android |

Run on Windows as before: start the API without `-Http`, then
`dotnet run --project ApexPost.Branch -f net10.0-windows10.0.19041.0` (or **Windows Machine** + F5 in Visual Studio).

### Sample data

`samples/shipments.csv` (UC5): 14 rows; 8 pass the app's checks (one of them, `APX-10000001`, already exists, so the API answers
409), 6 are invalid with six different reasons. Details: [samples/README.md](samples/README.md).
`ApexPost.Branch/Resources/Raw/branches.json` (UC6): 11 fictional ApexPost branches.

### AI usage (Week 9)

Tool: Claude (Anthropic). Used for: drafting the Week 9 code of ApexPost.Branch (Toolkit migration, routes, converters, behaviors,
the seven use cases, themes, permissions, platform settings), `samples/shipments.csv`, `branches.json`, the first draft of
WEEK9-DESIGN.md and this README section. Not used for **DECISIONS.md** or the handwritten summary: those are my own work, from my
own measurements. What I did: I built and ran the app on the lab VM, tested every use case on the Android emulator, on Windows
and on my own phone, took the screenshots and the recording, and made the measurements for D1–D8. My testing found ten problems
(WEEK9-DESIGN.md §13); I reported each one with its screenshot or crash log, the fixes were drafted with Claude, and I tested
each fix again on the device.

