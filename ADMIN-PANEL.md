# ApexPost Admin Panel (Week 6, Part B)

Project: `src/ApexPost.Admin` (Blazor Web App, .NET 10). Tests: `tests/ApexPost.Admin.Tests`.

The panel is a **frontend only**. Its only backend is the ApexPost API (`/api/v2/...`) through the Week 4 NSwag typed
client (`ApexPost.Client`). The project references `ApexPost.Client` and nothing else from the solution: no Application,
Infrastructure or EF Core reference, no connection string.

> **Coverage of the API.** The API exposes exactly two resources: shipments (list, details, create, update, delete, plus a courier-only status change) and scans (history read, plus a courier-only upload). The panel offers CRUD on shipments and a read view of scans, which is everything an Administrator is allowed to use; the courier-only actions are refused with 403 for an admin token, so the panel does not offer them (see "Limitations").

## Run it

```powershell
# 1. API (needs Jwt:SigningKey and ConnectionStrings:ApexPost from user secrets / environment, see README)
dotnet run --project src/ApexPost.Api --launch-profile ApexPost.Api      # https://localhost:54402

# 2. Admin panel
dotnet run --project src/ApexPost.Admin                                   # https://localhost:57600
```

Sign in with the **e-mail and password of an active Administrator** from the staff table (for the demo data: import it with the DemoSeed tool, for example `administrator04@example.test`, and the password you set in `APEXPOST_DEMO_DATA_PASSWORD`). The API checks them; the panel never sees the database.
The API address is `Api:BaseUrl` in `src/ApexPost.Admin/appsettings.json` (override with `Api__BaseUrl`).

## Decisions and reasons

| # | Decision | Reason |
|---|----------|--------|
| 1 | **Blazor Web App with static Server-Side Rendering** (no interactive render mode). Forms post back, enhanced navigation (`blazor.web.js`) gives SPA-like page updates. | The admin screens are forms and tables, so they do not need a live connection. Static SSR has no SignalR circuit, so `HttpContext` is always available. That is what lets the JWT stay in a server-side cookie. It also needs no WASM download, and there is far less to attack. |
| 2 | **The API JWT never reaches the browser's JavaScript.** It is stored in an encrypted, `HttpOnly`, `Secure`, `SameSite=Strict` session cookie (`SaveTokens`). A `DelegatingHandler` (`ApiTokenHandler`) adds it to each typed-client call. | A WASM or `localStorage` token is readable by any XSS. The cookie is not. |
| 3 | **Login** = the panel posts e-mail and password to the API's `POST /auth/login` and keeps the returned JWT. The API verifies the PBKDF2 hash, issues an `Admin` token only to active Administrators, answers every failure with the same 401 and rate-limits attempts (5 per minute, then 429). Only a token whose role is `Admin` creates a session. | Real credentials instead of a trusted id; one check in one place (the API). The development-only `/dev/token` is no longer used by the panel. |
| 4 | **Protected routes**: every page except `/login`, `/not-found` and `/Error` has `[Authorize(Policy = "Admin")]`. Unauthenticated users are redirected to `/login?returnUrl=...`. | Standard ASP.NET Core endpoint authorization, enforced before the page renders. |
| 5 | **Token expiry**: (a) the cookie lifetime equals the JWT `exp` and is not sliding; (b) `OnValidatePrincipal` rejects the session when the token is expired; (c) if the API still answers **401** (expired, tampered, or the signing key was rotated), `AdminPageBase` redirects to `/auth/expired`, which signs out and shows "Your session has expired" on the login page, then returns the user to the page they were on. | The user never sees a broken page, and the API remains the authority. |
| 6 | **`AdminApi` facade** turns every exception into `ApiResult<T>` / `ApiProblem` (status, title, detail, field errors). | One place maps NSwag's `ApiException<ProblemDetails>` / `ApiException<ValidationProblemDetails>`. Pages need no try/catch. (NSwag does not fill `ApiException.Response` here, so the typed `Result` is used and the raw body is only a fallback.) |
| 7 | **Error UX** (`ProblemAlert` + inline field messages): 400 shows a summary and a message under each field; 401 redirects to login; 403 "not allowed for your role"; 404 "not found"; 409 "conflict, reload"; 429 and 5xx get their own text; an unreachable API shows "The API is not reachable". | Covers B3. |
| 8 | **Form model only checks presence**; format and range rules (tracking number pattern, 0.1-70 kg, E.164) are answered by the API and displayed. | Rules live in one place, so the panel cannot drift from the API. |
| 9 | **Plain HTML + one CSS file, no component library.** | No third-party JavaScript or package supply chain in a security-focused week, and no CDN. |
| 10 | **No `MarkupString` / `Html.Raw` anywhere.** API text (messages, names, notes) is always HTML-encoded by Razor. The delete confirmation uses a static string, not interpolated data. | XSS requirement (A2). |
| 11 | `returnUrl` is accepted only if it is a local path (`SafeReturnUrl`, unit tested). | Prevents open redirects after login. |
| 12 | Security headers (`X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`), HSTS outside Development, antiforgery on all forms. | Baseline hardening for Burp testing (A3). |

## Features

| Area | Pages | API calls |
|------|-------|-----------|
| Login / logout | `/login`, `POST /auth/login`, `POST /auth/logout` | `POST /auth/login` (API) |
| Dashboard | `/` (six KPI cards, four SVG charts: status donut, created per day, top cities, status breakdown; latest 5) | `GET /api/v2/shipments` (one call per status for exact totals, three pages of 50 for the recent-shipment figures) |
| Shipments list | `/shipments` with status and city filter, page size, paging | `GET /api/v2/shipments` |
| Shipment details | `/shipments/{tracking}` with recipient, parcel and scan history | `GET /api/v2/shipments/{id}` |
| Create | `/shipments/create` | `POST /api/v2/shipments` |
| Update | `/shipments/{tracking}/edit` | `PUT /api/v2/shipments/{id}` |
| Delete | button on the details page (browser confirm, then POST) | `DELETE /api/v2/shipments/{id}` |
| Scans (read only) | `/scans?tracking=APX-...` | `GET /api/v2/shipments/{id}/scans` |

## Limitations (decisions the API owner may want to change)

* **Password sign-in is local to this API.** Credentials live in the staff table (PBKDF2). Sign-in is protected by the per-address
  rate limit (5 a minute) and by an **account lockout**: after 5 failed sign-ins for the same e-mail within 15 minutes that e-mail is
  locked for 15 minutes, even for the right password (the API answers 429 with `Retry-After`; the panel shows "too many attempts").
  The counter is kept per submitted e-mail whether or not the account exists, so the lock does not reveal which accounts exist.
  It lives in the API's memory, so a restart clears it. Not built, on purpose: multi-factor sign-in and self-service password reset
  (the brief asks for login, protected pages and token expiry); in production an identity provider would replace `POST /auth/login`
  and the panel's session handling would not change.
* **Scans are read-only.** `POST .../scans` and `PATCH .../status` are `CourierOnly` policies in the API, so an admin token
  gets 403. The panel does not offer actions it knows will be refused.
* Edit cannot change the tracking number (the API identifies the resource by it).

## Tests

`tests/ApexPost.Admin.Tests` (36 xUnit tests): JWT payload parsing and expiry, open-redirect guard, mapping of
400/401/403/404/409 and non-JSON bodies, mapping of the NSwag typed exceptions.

## Manual verification done (local, fictional data)

Redirect to login when unauthenticated (returnUrl kept); login; list with filters; create with invalid data shows field
errors (400); create valid; delete; 404 for an unknown tracking number; token invalidated by changing the API signing key
gives the "session expired" login page and returns to the original page.
Screenshots are in `docs/week6/admin/` (login, invalid login, session expired, list, create validation, created, deleted, 403, 404, 409). The list page also has a **tracking number** box that jumps straight to a shipment (a wrong number shows the API's 404 message).

## Dashboard charts (decision 11)

The dashboard shows KPI cards and four charts drawn as **inline SVG** by small components in `Components/Charts`
(`DonutChart`, `ColumnChart`, `HorizontalBars`). Reasons: the panel's Content-Security-Policy is `default-src 'self'`, so there
is no inline style, no external script and no CDN; SVG attributes and CSS classes are enough, and no JavaScript charting library
is needed. The figures are computed in `Services/DashboardStats.cs` (unit-tested in `DashboardStatsTests`) from the API only:
exact totals per status (one `GET` per status) and the 150 most recent shipments for the per-day, city and weight figures. The
page says which figures use the recent sample.
