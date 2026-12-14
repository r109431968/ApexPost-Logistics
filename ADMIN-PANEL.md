# ADMIN-PANEL.md - ApexPost Admin (Week 6, Part B)

ApexPost Admin is a Blazor front end that lets operations staff manage shipments without calling the API by hand.
Its **only backend is ApexPost.Api**: it has no connection string, no DbContext and no reference to Application, Domain or Infrastructure.
Every call goes through the Week 4 typed client (`ApexPost.Client`, generated from `contracts/v2.json`).

```
Browser --(SignalR circuit)--> ApexPost.Admin (Blazor Server) --(HTTPS + Bearer JWT, typed client)--> ApexPost.Api --> SQL Server
```

Screenshots: `docs/week6/b-*.png`, taken by `scripts/admin-screenshots.ps1` (Playwright drives Microsoft Edge through the panel; the step log is `docs/week6/b-playwright-run.txt`): sign-in (b-01), failed sign-in (b-02), dashboard (b-03), list and filter (b-04, b-05), details with scans (b-06), create with required-field and API validation errors (b-07, b-08), created (b-09), edited (b-10), 409 on an impossible status (b-11), delete confirmation and result (b-12, b-13), shipment not found (b-14), page not found (b-15), signed out (b-16), courier view and 403 (b-17, b-18), session end time and expired session (b-19, b-20; API started with `-TokenMinutes 2`).

## 1. How to run

```powershell
# 1. API (once: .\scripts\set-dev-secrets.ps1 for the signing key, demo password and partner key)
dotnet run --project ApexPost.Api --launch-profile https          # https://localhost:7241
# 2. Admin panel
dotnet run --project ApexPost.Admin --launch-profile https        # https://localhost:7341
```

Sign in with `admin` (everything) or `courier007` (read-only, may change a status). The password is the demo password that
`set-dev-secrets.ps1` printed. The API address is `ApexPostApi:BaseUrl` in `ApexPost.Admin/appsettings.json`.

## 2. Decisions and reasons

| Decision | Choice | Why |
|---|---|---|
| Which API resources the panel covers | **Shipments**: full CRUD (list with filter and paging, details, create, edit, status change, delete). **Scans**: read view on the details page. **Token**: the sign-in. Not in the panel: the scan upload and the partner endpoint | These are all the endpoints of the v2 API. The API has no update or delete for scans; scans are created only by the courier app's offline batch upload (`POST .../scans`, a courier's own batch, safe to repeat), so an admin form for it would fake courier data. `GET /api/v2/partner/shipments/{id}` is for partner systems with an API key (a JWT is not accepted there) and shows less than the details page. |
| Render mode | **Interactive Server, no prerendering**, set once on `Routes` | The JWT stays on the server, inside the circuit. It is never written into the page, so script in the browser (an XSS) cannot steal it, and the API needs no CORS because the browser never calls it. Without prerendering there is no first pass that does not know the user. |
| Where the token lives | `AdminSession` (scoped = one per circuit) + an **encrypted** copy in the tab's `sessionStorage` (`ProtectedSessionStorage`, ASP.NET Core Data Protection) | F5 does not sign the user out, but the browser only ever holds ciphertext, and closing the tab forgets it. No cookie is issued, so there is no CSRF surface. |
| How the token reaches the API | A new `HttpClient` per call from `IHttpClientFactory`, with the circuit's token in `Authorization` | A `DelegatingHandler` cannot be used: handlers live in their own DI scope and cannot see the circuit's session. The factory still pools the real handlers. |
| Page protection | `MainLayout` wraps `@Body` in `<AuthorizeView>`; not authorised -> `RedirectToLogin` | Every page that uses the main layout is protected by default; only `/login` uses `LoginLayout`. `[Authorize]` on pages was not used because it also puts authorization metadata on the server endpoints, which would need an ASP.NET Core authentication scheme that this front end does not have. **The real boundary is the API**, which checks token and role on every call. |
| Roles | Admin = everything. Courier = read-only + status change (the API allows couriers to PATCH a status). Admin-only buttons stay visible for a courier with an "Admin only" badge | The API is what enforces the role, so the panel shows its 403 clearly instead of hiding the problem. This also makes the 403 handling testable from the UI. |
| Token expiry | Session ends 15 s before the token (`AdminSession.ExpirySafetyMargin`); a **timer** fires at that moment; every call checks the session first; a **401** from the API also signs out | The user is sent to `/login?reason=expired&returnUrl=...` even while idle, sees "Your session has expired", and lands back on the same page after signing in. |
| Return URL | `LocalReturnUrl.Sanitize` accepts only local paths (`/...`, not `//`, `/\`, `://`, control characters, not `/login`) | Prevents an open redirect through `?returnUrl=`. Tested in `LocalReturnUrlTests`. |
| Component library | **Bootstrap 5.3.3** (bundled in `wwwroot/lib`, MIT) + **QuickGrid** (Microsoft) | No third-party component library: fewer dependencies to keep patched and nothing to learn for the next developer. QuickGrid gives server-side paging and sorting with very little code. |
| Validation | The form checks only required fields and lengths; **the API's rules** (formats, 0.1-70 kg, tracking number pattern) come back as `ValidationProblemDetails` and are shown **next to the matching input** | One source of truth: the panel can never accept something the API rejects or the other way round. `ShipmentFormModel.PropertyFor` maps `RecipientPhone`, `recipientPhone`, `$.recipientPhone` and `request.RecipientPhone` to the right field. |
| Errors | One component, `ApiErrorAlert`, for every page | Same look everywhere: heading by status, the API's title/detail, field errors and the **trace id** (the same id as in the API logs and the trace view). |
| Paging and filtering | Server side (`page`, `pageSize`, `status`, `city` of `GET /api/v2/shipments`) | Never loads all shipments into the browser or the circuit. The dashboard links straight to a filtered list (`/shipments?status=InTransit`). |
| Telemetry | Every API call is a custom span `ApexPost.Admin.<operation>`; logs go through the same Serilog conventions as the API | One trace shows Admin -> API -> SQL (OBSERVABILITY.md). |
| Security headers | CSP `default-src 'self'; script-src 'self'; style-src 'self'; frame-ancestors 'none' ...`, nosniff, X-Frame-Options DENY | Blazor Server needs no inline script, no inline style and no `eval`, so nothing `unsafe-*` is allowed (Sonar S7039 was raised on a first version that allowed inline styles; fixed). |
| Output encoding | Razor's normal encoding everywhere, no `MarkupString` | Text from the API (problem details, names) cannot inject markup. |

## 3. Structure

```
ApexPost.Admin/
  Program.cs                      composition root: Razor components, auth state, typed client, observability, headers
  Auth/
    AdminSession.cs               the signed-in user of one circuit (token, name, role, end of session)
    AdminAuthenticationStateProvider.cs   tells Blazor who is signed in; expiry timer; encrypted restore after F5
    AccessTokenReader.cs          reads name/role/exp from the JWT payload (display only; the API validates)
  Services/
    AdminApi.cs                   the ONLY way out: typed client + token + span + error translation + 401 -> sign-out
    ApiError.cs / ApiErrorTranslator.cs   ProblemDetails, ValidationProblemDetails, 401/403/404/409/429, API down
    ShipmentFormModel.cs          create/edit form and mapping of server field names
    LocalReturnUrl.cs             open-redirect-safe return URL
    FlashMessages.cs              "Shipment created" messages across a navigation
    AdminSecurityHeaders.cs       CSP without "unsafe-*", nosniff, no framing (SEC-18)
  Components/
    App.razor, Routes.razor, _Imports.razor
    Layout/   MainLayout (protected), LoginLayout, NavMenu (user, role, end of session, sign out)
    Pages/    Login, Home (dashboard), NotFound, Shipments/{List, Details, Create, Edit}
    Shared/   ApiErrorAlert, ShipmentForm, ConfirmDialog, StatusBadge, AdminOnlyMark, RedirectToLogin, FlashMessageList
ApexPost.Admin.Tests/             return URL, token reading, session expiry, error translation, field mapping, headers
```

## 4. Screens and the API calls behind them

| Screen | Route | API (typed client) | Errors shown |
|---|---|---|---|
| Sign in | `/login` | `CreateTokenV2Async` | 400, 401 ("Sign-in failed"), 429 (too many attempts), API down |
| Dashboard | `/` | `ListShipmentsV2Async(1, 1, status)` per status | 401 -> sign-in |
| Shipments | `/shipments` | `ListShipmentsV2Async(page, 10, status, city)` | 400 (bad filter), 401 |
| Details + scans | `/shipments/{tracking}` | `GetShipmentV2Async`, `ListScansV2Async` | **404** unknown tracking number |
| Change status | details page | `UpdateShipmentStatusV2Async` | **409** impossible move (e.g. Delivered -> Created) |
| Delete | details page (confirm dialog) | `DeleteShipmentV2Async` | **409** not Created any more, **403** courier |
| Create | `/shipments/new` | `CreateShipmentV2Async` | **400** next to fields, **409** tracking number exists, **403** courier |
| Edit | `/shipments/{tracking}/edit` | `GetShipmentV2Async`, `ReplaceShipmentV2Async` | 400 next to fields, 409 already Delivered/Failed, 403, 404 |

## 5. How the panel handles an expired token (viva)

1. At sign-in the panel stores the session end = min(now + `expiresInSeconds`, token `exp`) - 15 s.
2. `AdminAuthenticationStateProvider` starts a timer for that moment. When it fires, the session is cleared and Blazor is told the
   user is anonymous. `MainLayout`'s `AuthorizeView` switches to `RedirectToLogin`, which goes to
   `/login?returnUrl=<current page>&reason=expired`. The sign-in page says "Your session has expired".
3. Before every API call `AdminApi` checks the session; an expired one never reaches the API.
4. If the API still answers **401** (for example it was restarted with a new signing key), `AdminApi` signs out with reason
   `Expired`, so the same redirect happens.
5. After signing in again, the user lands on the page they were on (`LocalReturnUrl` makes sure it is a page of this panel).

Sign-out clears the circuit and the encrypted browser copy. The API is stateless (JWT), so a copied token would stay valid until it
expires (15 minutes). This is an accepted risk, kept small by the short lifetime (SECURITY-FINDINGS.md).

## 6. Tests

`dotnet test ApexPost.Admin.Tests`: open-redirect protection, token reading (including garbage input), session end and safety margin,
principal without the token, error translation for 400/401/403/404/409/429/502 and non-JSON bodies, server field name mapping,
form-to-request mapping, success messages across a navigation (`FlashMessagesTests`), the protection headers and the strict
Content Security Policy (`AdminSecurityHeadersTests`, SEC-18). The API behaviour behind the screens is
covered by the existing API integration tests.

**Found by the end-to-end run.** The first Playwright run (`scripts/admin-screenshots.ps1`, 2026-12-13) passed 18 of 21 steps;
b-09 (created), b-10 (saved) and b-13 (deleted) waited in vain for their success message. The action itself had worked (the URL
had moved to the new page), but `FlashMessageList` marked a message as "shown" after its first render - on the page the action
was still on - so the navigation right after removed it. Fix: a message now knows whether it has reached its page
(`FlashMessages.Success` for actions that navigate, `SuccessHere` for the status change, which stays on the page) and only
navigations decide when it goes, not render timing. `FlashMessagesTests` (4 tests) keep it fixed; the screenshots were taken
again after the fix. Unit tests of the parts could not see this: it only showed up when the whole panel ran in a browser.
