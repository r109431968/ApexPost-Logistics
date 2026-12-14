# OBSERVABILITY.md - logging and telemetry (Week 6, A5)

All three hosts (ApexPost.Api, ApexPost.Web, ApexPost.Admin) call one method, `builder.AddApexPostObservability("<service name>")`
in `ApexPost.Observability`, so they follow the same conventions. Telemetry goes to the **.NET Aspire dashboard** over OTLP
(OpenTelemetry was chosen instead of Application Insights: no Azure subscription is needed, it runs locally in Docker, and the code
is vendor-neutral, so switching to Application Insights later only means adding its exporter).

Screenshots: `docs/week6/a5-*.png` (structured console log, JSON log file, trace Admin -> API -> SQL, `apexpost.scans.*` metrics,
log entry with the same trace id, `traceparent` header in Burp).

## 1. How to run it

One command starts the dashboard and the three apps, sends demo traffic (including one request with a fixed `traceparent`) and
prints where each screenshot is:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\week6-run.ps1        # -Stop closes the app windows again
```

| Screenshot | What it shows |
|---|---|
| `a5-01-console-log.png` | API console: structured lines with `trace=`, `CorrelationId`, `CourierId`, `UserRole` |
| `a5-02-log-file.png` | `ApexPost.Api/logs/apexpost-api-<date>.json` (compact JSON, one event per line); event 4003 with `RecipientName` / `RecipientPhone` as `***` |
| `a5-03-dashboard-logs.png` | Aspire dashboard, Structured logs of `apexpost-api` |
| `a5-04-trace-by-id.png` | the trace of the request sent with `traceparent: 00-0af7651916cd43dd8448eb211c80319c-...` |
| `a5-05-trace-admin-api-sql.png` | one trace across Admin -> API -> SQL: Blazor route span, `ApexPost.Admin.GetShipment`, HTTP GET, API request, SQL (section 5) |
| `a5-06-trace-upload-span.png` | the custom `ApexPost.UploadScans` span and its tags |
| `a5-07-metrics.png` | `apexpost.scans.uploaded` / `apexpost.scans.per_batch` |
| `a5-08-correlation-id.png` | `X-Correlation-Id` response header = trace id |

By hand, the same thing is:

```powershell
# Aspire dashboard (UI on 18888, OTLP gRPC on 4317). The login token is printed in the container log.
docker run -d --name aspire-dashboard -p 18888:18888 -p 4317:18889 mcr.microsoft.com/dotnet/aspire-dashboard:latest
docker logs aspire-dashboard        # copy the "t=..." login link

dotnet run --project ApexPost.Api   --launch-profile https
dotnet run --project ApexPost.Admin --launch-profile https
```

The launch profiles set `OpenTelemetry__OtlpEndpoint=http://localhost:4317`. Without that setting (tests, CI) nothing is exported,
so a test never waits for a collector. Console and file logs work either way.

## 2. Logging conventions

| Rule | How |
|---|---|
| Structured logging with Serilog | `Serilog.AspNetCore`; Serilog is the logging **provider** behind `Microsoft.Extensions.Logging`, so every `ILogger<T>` call goes through Serilog, and test providers (the Week 3 EF command counter) still work |
| Message templates, never interpolation | `logger.Log(level, "Scan batch for {TrackingNumber} from courier {CourierId}: {Accepted} accepted ...", ...)` - the values become searchable properties. `$"..."` in a log call is not used (Sonar S2629 / CA2254 would flag it). |
| Levels in configuration | `Serilog:MinimumLevel` in `appsettings.json`: Default `Information`; `Microsoft`, `Microsoft.EntityFrameworkCore`, `System.Net.Http.HttpClient` = `Warning`; `Microsoft.Hosting.Lifetime` = `Information`. Development: Default `Debug`. ApexPost.Web Development keeps EF commands at `Information` (the Week 3 N+1 evidence). |
| Two sinks (+ OTLP) | Console (readable, with `trace=` and all properties) and a **rolling JSON file** `logs/apexpost-<service>-<date>.json` (Compact JSON, daily, 10 MB roll, 7 files kept). With an OTLP endpoint, logs also go to the dashboard, linked to their trace. `logs/` is in `.gitignore`. |
| Enrichers | `Application` (apexpost-api / -web / -admin), `Environment`, `MachineName`, `CorrelationId` (per request), `CourierId` and `UserRole` (per request, after authentication), `TraceId` / `SpanId` (automatic, from the current Activity). **No user name, e-mail or other personal data.** |
| One line per request | `UseSerilogRequestLogging`: `HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed} ms` + `UserRole`, `CourierId`. 5xx/exceptions = Error, slower than 1 s = Warning. The query string, headers and body are never logged. (ApexPost.Web keeps its Week 2 request logging middleware, which already writes a structured line.) |
| Correlation id | `TraceCorrelationMiddleware` (API, Admin; the Web app keeps its Week 2 `CorrelationIdMiddleware`) reuses a safe incoming `X-Correlation-Id` (1-64 of `A-Z a-z 0-9 - _ .`), otherwise uses the **W3C trace id**, so log, response header and trace view show the same value. |

Example (console, API; the shape of a line - replace it with a real line from your run):

```
[10:42:17 INF] ApexPost.Application.Services.ParcelService: Scan batch for "APX-10000004" from courier "courier-007": 1 received, 1 accepted, 0 duplicates skipped, 0 rejected trace=4bf92f3577b34da6a3ce929d0e0e4736 {"SourceContext": "...", "CorrelationId": "4bf92f3577b34da6a3ce929d0e0e4736", "CourierId": "courier-007", "Application": "apexpost-api", "Environment": "Development", "MachineName": "LABVM01", ...}
```

## 3. What is never logged, and how that is enforced

Never: passwords, access tokens, `Authorization` headers, API keys, signing keys, connection strings, cookies, and recipients'
name, phone, address and e-mail (personal data).

Two layers in `ApexPost.Observability/Masking`, added in code so configuration cannot switch them off:

1. **`SensitiveDataDestructuringPolicy`** - for objects logged with `@`: a property whose name contains `password`, `secret`,
   `token`, `apikey`, `authorization`, `signingkey`, `connectionstring`, `cookie`, `recipientname`, `username`, `phone`, `email`
   or `address` (case-insensitive, `-`/`_` ignored) is written as `***`, and its getter is not even called.
2. **`SensitiveDataMaskingEnricher`** - the last enricher of every logger. It walks every property of every event (also nested
   objects, lists, dictionaries and log-context properties) and masks by name; inside any text it replaces JWTs (`eyJ...`),
   `Bearer ...` and `password = x` / `apiKey: x` pairs (this catches a record logged without `@`).

Proof: `ApexPost.UnitTests/Observability/SensitiveDataMaskingTests.cs` (named property, object with `@`, API key and token in an
object, JWT inside a header text, record without `@`, header dictionary, log-context property, name detection). The JSON log
sample in `docs/week6/a5-02-log-file.png` shows `***` where a value was masked: event **4003 `ShipmentCreated`** (`Shipment {TrackingNumber} created for {RecipientName}, {RecipientPhone}, in {RecipientCity}`) carries the recipient's name and phone on purpose as the visible test of the safety net - they reach every sink as `***`, while the tracking number and the city stay readable for support.

Two problems were found by reading the first real console output (2026-12-13) and fixed with tests:
* **UserRole was always `anonymous`** for couriers and admins: the request log looked only for `ClaimTypes.Role`, but the API's
  JWTs keep the claim name `role` (`MapInboundClaims = false`). `ObservabilityExtensions.RoleOf` now reads each identity's own
  `RoleClaimType` (`RequestLogRoleTests`, 3 tests).
* **Over-masking**: Kestrel's `Now listening on: {address}` came out as `***`, because the name contains "address". A property
  named exactly `address` whose value is a plain http(s) URL (no user info, no query string) is now kept; a postal address, or a
  URL that could carry a secret, is still masked (5 new cases in `SensitiveDataMaskingTests`).

Design rule on top: code logs ids (`TrackingNumber`, `CourierId`, `ScanId`), never people.

## 4. Telemetry (OpenTelemetry)

| Signal | Sources |
|---|---|
| Traces | ASP.NET Core requests, `HttpClient` calls (Admin -> API), **SQL Server** commands (`OpenTelemetry.Instrumentation.SqlClient`, EF Core uses Microsoft.Data.SqlClient), custom sources `ApexPost.*` |
| Metrics | ASP.NET Core (`http.server.request.duration`, ...), HttpClient, .NET runtime (`System.Runtime`: GC, thread pool, exceptions), custom meters `ApexPost.*` |
| Logs | Serilog OTLP sink (with trace id / span id, so the dashboard links each log line to its trace) |
| Exceptions | Recorded on the request span (ASP.NET Core instrumentation) and logged by the API's exception handler / request logging (Error level) |

Custom telemetry (`ApexPost.Application/Diagnostics/ApexPostTelemetry.cs`, only `System.Diagnostics` types, so the Application layer
has no OpenTelemetry package):

| Name | Kind | Meaning |
|---|---|---|
| `ApexPost.UploadScans` | span (ActivitySource `ApexPost.Parcels`) | the whole scan upload use case; tags `apexpost.tracking_number`, `apexpost.courier_id`, `apexpost.scans.received/accepted/duplicates/rejected` |
| `apexpost.scans.uploaded` | counter `{scan}`, tag `outcome` = accepted / duplicate / rejected | scans received in upload batches |
| `apexpost.scans.per_batch` | histogram `{scan}` | accepted scans per batch ("scans uploaded per batch") |
| `ApexPost.Admin.<operation>` | span (ActivitySource `ApexPost.Admin`) | every Admin panel API call (ListShipments, ChangeStatus, ...); status Error with the HTTP status on failure |

## 5. One request traced across components (viva)

Example from the dashboard (`docs/week6/a5-05-trace-admin-api-sql.png`): an admin opens the details page of a shipment.
Trace `009019964a400517bcc9c055d343c1db`, 2 resources, depth 5, 10 spans, 34 ms:

```text
apexpost-admin  Route /shipments/{TrackingNumber} -> ...ShipmentDetails          Blazor's own span (.NET 10)
apexpost-admin    ApexPost.Admin.GetShipment                                       custom span (AdminApi)
apexpost-admin      HTTP GET 200                                                   HttpClient, sends traceparent
apexpost-api          GET api/v{version:apiVersion}/shipments/{trackingNumber}     ASP.NET Core request span
apexpost-api            SELECT [p].[TrackingNumber] ...                            SqlClient span (localdb)
apexpost-admin    ApexPost.Admin.ListScans
apexpost-admin      HTTP GET 200
apexpost-api          GET api/v{version:apiVersion}/shipments/{trackingNumber}/scans
apexpost-api            SELECT [Parcels], SELECT [ParcelScans]
```

1. **Admin panel** - in .NET 10, Blazor starts its own span for every navigation (`Route ...`) and event (`Event onclick -> ...`)
   of the circuit; it is the root of the trace (trace id T). The page's `OnParametersSetAsync` calls `AdminApi`, which starts the
   custom span `ApexPost.Admin.GetShipment` as its child. A click works the same way, for example `Event onclick -> ...` ->
   `ApexPost.Admin.ChangeStatus` -> `PATCH .../status`.
2. The `HttpClient` call gets a child span and the request carries the **W3C `traceparent`** header:
   `traceparent: 00-<T: 32 hex>-<span id of the HTTP GET span: 16 hex>-01`.
3. **API** - ASP.NET Core reads `traceparent`, so its request span continues trace T. `TraceCorrelationMiddleware` sets
   `CorrelationId` = T, and every Serilog line of the request carries `TraceId` = T.
4. **SQL** - EF Core's commands become SQL client spans under the request span.
5. **Logs** - **Structured logs**, filtered by that trace, shows the Admin and API lines; the JSON log file has `"@tr": "T"`. If
   the API answers with an error, the problem details' `traceId` (shown by the Admin panel's alert) contains T as well.

How to find such a trace in the Aspire dashboard (13.x): the filter of the **Traces** list matches only the name of the trace's
root span, not the names of the spans inside it, and not the trace id. So search for the page (`ShipmentDetails`) or the event,
not for `GetShipment`, and pick a row whose **Spans** column lists both `apexpost-admin` and `apexpost-api`. Another way: in
**Structured logs** of `apexpost-api`, filter by the tracking number and click the **Trace** link of the request line. A known
trace id is opened directly with `http://localhost:18888/traces/detail/<trace id>`. Blazor also creates many small one-span
traces (renders and events of the circuit), so choose the resource `apexpost-admin` first.

For a scan upload (courier client -> API -> SQL) the same chain contains the custom `ApexPost.UploadScans` span between the request
span and the SQL spans. The `traceparent` header can be seen in Burp's Proxy history (A3).

## 6. Configuration

Packages (`ApexPost.Observability.csproj`, pinned to the versions restored on the lab VM, see
`docs/week6/a5-observability-packages.txt`): Serilog.AspNetCore 9.0.0, Serilog.Sinks.OpenTelemetry 4.3.1,
OpenTelemetry.Extensions.Hosting / Instrumentation.AspNetCore / Instrumentation.Http / Instrumentation.SqlClient /
Exporter.OpenTelemetryProtocol 1.21.0.

`ApexPost.Api/appsettings.json` (Web and Admin are the same with their own file name):

```json
"Serilog": {
  "MinimumLevel": {
    "Default": "Information",
    "Override": {
      "Microsoft": "Warning",
      "Microsoft.Hosting.Lifetime": "Information",
      "Microsoft.EntityFrameworkCore": "Warning",
      "System.Net.Http.HttpClient": "Warning"
    }
  },
  "WriteTo": [
    { "Name": "Console", "Args": { "outputTemplate": "[{Timestamp:HH:mm:ss} {Level:u3}] {SourceContext}: {Message:lj} trace={TraceId} {Properties:j}{NewLine}{Exception}" } },
    { "Name": "File", "Args": { "path": "logs/apexpost-api-.json", "rollingInterval": "Day", "retainedFileCountLimit": 7,
        "fileSizeLimitBytes": 10485760, "rollOnFileSizeLimit": true,
        "formatter": "Serilog.Formatting.Compact.CompactJsonFormatter, Serilog.Formatting.Compact" } }
  ]
}
```

`Properties/launchSettings.json`: `"OpenTelemetry__OtlpEndpoint": "http://localhost:4317"`.
In code (`ObservabilityExtensions`): enrichers, masking, OTLP sink, OpenTelemetry tracing/metrics with the instrumentations above.
