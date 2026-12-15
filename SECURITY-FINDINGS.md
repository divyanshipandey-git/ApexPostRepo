# Security findings (Week 6, A2 and A3)

Scope: this repository (public), tested only on the author's own machine (`https://localhost:54402` API, `https://localhost:57601`
Admin). All data is fictional. No real secret appears in this file; where a secret was involved only its location is named.

## 1. How the code was scanned

| Method | What it covers | Result |
|---|---|---|
| SonarAnalyzer.CSharp (local analyzer, see QUALITY-REPORT.md) | security hotspots, injection and crypto rules | no vulnerability rule fired on real code |
| .NET analyzers `CA2100`, `CA3xxx`, `CA5xxx` (AnalysisMode=All) | SQL built from strings, weak crypto, TLS | none on real code; `CA2100` fires on the demo sample (F-10) |
| `dotnet list package --vulnerable --include-transitive` | known-vulnerable NuGet packages | one advisory, fixed (F-04) |
| Manual pattern search: `git grep` for `FromSqlRaw`, `ExecuteSql`, `Html.Raw`, `MarkupString`, `innerHTML`, `password`, `apikey`, `secret`, `Bearer` | SQLi, XSS, hard-coded secrets in the working tree | see table |
| History search: `git log -S"<value>"` over all branches, plus `git log --all -p` for key-like strings | secrets that were committed and later removed | F-01, F-02, F-03 |

Not run: CodeQL / Semgrep / a hosted SAST service (not available offline here). A reviewer who has them should add their output; this report does not claim their coverage.

## 2. Findings

Severity is my own rating (High, Medium, Low, Info). "Fix commit" gives the commit hash on the fix branch and the merged pull request (PRs were merged with merge commits, so the hashes are in the history of `master`; check with `git branch -r --contains <hash>`).

| ID | Tool | Category | File:line | Severity | Status | Fix commit | Reasoning |
|---|---|---|---|---|---|---|---|
| F-01 | git history search | Hard-coded secret | `src/ApexPost.Api/Program.cs` in commit `b6d1539` (a fallback JWT signing key string) | **High** | Fixed + **rotated** | removal `cadea5d` (earlier); rotation = new random 64-char value in User Secrets (not a commit) | The fallback key was public in history and the key actually in use locally was identical, so it counted as leaked. Removing it from HEAD is not enough because history is public: the key was replaced, so tokens signed with the old one are rejected (the Admin panel correctly showed "session expired"). History was not rewritten (public repo, shared branches); the leaked value is no longer valid. |
| F-02 | git history search | Hard-coded secret | `appsettings.Development.json` in commit `689fd78` (`ApiKey` placeholder) | Low | Fixed | `cadea5d` | A placeholder value, not a production key; removed, and the partner key is now read from User Secrets and compared as a SHA-256 hash with `FixedTimeEquals`. |
| F-03 | manual search | Hard-coded credential (demo) | `DemoSeed` password constant (commits `b5cbe90`, `f7d4d1c`, `e51fe97`) | Low | **Fixed in code** (value stays in old history) | `fcc2c71` | The constant was removed from the source: the demo password now comes from user secrets (`DemoData:Password`) or `APEXPOST_DEMO_DATA_PASSWORD` and must be 12 to 256 characters (`DemoDataProvisioner`). The old value is still in the early commits above; it only protected seeded fictional demo accounts on a local database, was never used by an API path, and must be changed if the demo is ever deployed anywhere. History was not rewritten. |
| F-04 | `dotnet list package --vulnerable` | Vulnerable dependency | `Microsoft.Bcl.Cryptography 10.0.2` (transitive), advisory GHSA-jhxf-6qff-p2jg | Medium | Fixed | `160cc1b` on `week6/sast-nuget`, [PR 17](https://github.com/divyanshipandey-git/ApexPostRepo/pull/17) | Pinned the patched 10.0.16 in each project; NuGet audit plus warnings-as-errors turned it into a build error, so a regression cannot slip in. Serilog.AspNetCore 11 was avoided because it pulled a flagged System.Text.Json. |
| F-05 | manual + analyzer | SQL injection | `SqlRepositories.cs` (`FromSqlRaw`, `ExecuteSqlInterpolated`), Couchbase SQL++ | Info | **No real instance** | n/a | All SQL uses parameters: `ExecuteSqlInterpolated`/`FromSqlInterpolated` (parameterised by EF), `FromSqlRaw` with real `SqlParameter` objects, SQL++ with `$param` bindings. Live probe in section 4 confirms. A demo is on branch `week6-vuln-demo` (F-10). |
| F-06 | manual search | XSS | all Razor/Blazor components, `Login.cshtml:92` | Info | **No real instance** | n/a | No `Html.Raw`, no `MarkupString`. `innerHTML` at `Login.cshtml:92` assigns a constant SVG string, not input (false positive). Razor and Blazor encode by default. The Admin panel also had an inline `confirm()` that interpolated data; made static (see F-09). |
| F-07 | manual review + Burp-style probe | **Broken object-level authorization (IDOR)** | `ShipmentApiService.GetScanHistory*`, `GetShipment*`; `ScansController`, `ShipmentsController` | **High** | Fixed | `c65d916` on `week6/authz-hardening`, [PR 21](https://github.com/divyanshipandey-git/ApexPostRepo/pull/21) | Any authenticated courier could read other couriers' scans (GPS, notes, signature) by calling the same URL with their own token. Scans are now filtered by the caller's `courierId` claim; Admin and the partner endpoint still see all; a non-admin without the claim sees none (fail closed). Five integration tests fail on the old code and pass on the new. |
| F-08 | manual review | Insecure storage | Offline Couchbase Lite store (`CouchbaseScanRepository`) | Medium | Fixed | `89b6afb` on `week6/secure-offline-store`, [PR 18](https://github.com/divyanshipandey-git/ApexPostRepo/pull/18) | Couchbase Lite Community cannot encrypt the DB file, so scan `notes` and `location` (free text, can contain personal data) were readable on disk. Now AES-256-GCM per field with a random key held DPAPI-protected; tamper and wrong-key tests included. Token storage was already DPAPI-protected. |
| F-09 | live check | Missing security headers (Admin) | `src/ApexPost.Admin/Program.cs` | Low | Fixed | `a8e8e95` on `week6/admin-csp`, [PR 24](https://github.com/divyanshipandey-git/ApexPostRepo/pull/24) | The Admin panel sent no CSP. Added `default-src 'self'; frame-ancestors 'none'; form-action 'self'; object-src 'none'; base-uri 'self'` and moved the one inline `onclick` into `confirm.js` so inline script stays forbidden. |
| F-10 | `CA2100` | SQL injection / XSS sample | `src/ApexPost.Api/Demo/VulnerabilityDemo.cs` on branch `week6-vuln-demo` | Info (demo) | **Never merged** | `1b48f5f` on branch `week6-vuln-demo` only (not an ancestor of `master`) | Required demo because F-05/F-06 have no real instance. CA2100 flags the concatenated query (line 15) and not the parameterised one. The reflected-XSS sample is **not** flagged by any analyzer I ran: string concatenation into HTML needs taint-analysis tooling (CodeQL, Semgrep) or review. |
| F-11 | manual review | Information exposure | `/dev/token` echoes the submitted `courierId` in a problem+json `detail` | Low | Accepted | n/a | JSON content type (no HTML context), endpoint is Development-only and loopback-only. |
| F-12 | manual review | Recipient PII visible to all couriers | `GET /api/v2/shipments`, `/{id}` | Low | **Mitigated** (residual risk accepted) | this commit | The paged list `GET /api/v2/shipments` now masks the recipient phone for every non-admin caller (`ContactMasking.MaskPhone`: `+15550100` becomes `+******00`), so one call no longer hands a courier every recipient number. Opening one shipment still returns the full phone and address, because the courier needs them to deliver. Admin sees everything. Scan-level data is restricted (F-07). Tests: `ContactMaskingTests` (8) and three integration tests (courier list masked, admin list full, courier detail full). Still open: any courier can open any shipment by tracking number; a strict model (only parcels assigned to the courier) needs an assignment concept the domain does not have yet. |
| F-13 | manual review | No HSTS in Development | API, Admin | Info | By design | n/a | `UseHsts()` is enabled outside Development, as recommended by ASP.NET Core (HSTS must not be cached for localhost). |
| F-14 | manual review | **Weak authentication (Admin panel)** | `src/ApexPost.Admin/Auth/AuthEndpoints.cs` (login) and `/dev/token` | Medium | Fixed | `c515dd9` (the SyncService, Program.cs and other refactors are in `e4d342e`) | The panel signed in with an administrator **id only** (no password) through the development token endpoint. Replaced by `POST /auth/login` on the API: e-mail and password are checked against the staff table with the PBKDF2 hasher, only an active Administrator receives an `Admin` token, every failure returns the same 401 (no user enumeration), a rate limit allows 5 attempts per minute per client address (429 after that), and an **account lockout** (added later) locks an e-mail for 15 minutes after 5 failed sign-ins within 15 minutes (429 with `Retry-After`, also for the correct password; the counter is kept per submitted e-mail whether or not the account exists, so the lock does not reveal accounts; in-memory, so a restart clears it). Neither e-mail nor password is logged. Tests: `StaffLoginEndpointTests` (14, six of them for the lockout: lock, reset on success, expiry, unknown e-mail, old failures, clean-up of finished entries) and `LoginEndpointTests` (Admin). |
| F-15 | Burp (response headers) | Information disclosure | `src/ApexPost.Api/Program.cs`, `src/ApexPost.Admin/Program.cs` | Low | Fixed | this commit | Kestrel sent `Server: Kestrel` on every response. `AddServerHeader = false` removes it; re-tested with `curl -I` on the running API (no `Server` header). A TestServer test cannot see this header, so the check is the live request. |

Secrets policy applied while doing this work: nothing secret was committed; the connection string and keys live only in User Secrets / environment variables; `.env*`, `*.log`, `*.dmp` and `*.json` (except appsettings) are git-ignored.

## 3. Burp testing

Tool: Burp Suite (Community), proxy listener `127.0.0.1:8080`, browser or curl pointed at it, **only** `localhost`.
The requests below were sent through Burp Suite Community 2026.12.2 (proxy `127.0.0.1:8080`, Intercept off) from curl, so every request and response is in Burp's HTTP history. Screenshots are in `docs/week6/burp-*.png`; JWTs and cookie values in them are blacked out and the signing key was rotated after the session. The first column of each table below says which screenshot shows the result.

| Screenshot | Shows |
|---|---|
| `docs/week6/burp/burp-01-no-token-401.png` | no token, 401 ProblemDetails |
| `docs/week6/burp/burp-02-tampered-jwt-401.png` | altered payload, 401 `invalid_token` |
| `docs/week6/burp/burp-03-alg-none-401.png` | `alg: none` token, 401 |
| `docs/week6/burp/burp-04-courier-create-403.png` | courier creating a shipment, 403 |
| `docs/week6/burp/burp-05-idor-courier2-no-foreign-scans.png` | COURIER-002 token on another courier's shipment, empty list (after the fix) |
| `docs/week6/burp/burp-20-delete-courier-403.png` | Courier token on `DELETE /api/v2/shipments/APX-99999999` gives 403 ProblemDetails (token blacked out) |
| `docs/week6/burp/burp-19-idor-before-courier2-sees-foreign-scans.png` | **Before the fix**: Repeater on the pre-fix code (`c65d916^`, run on loopback port 5199): COURIER-002 gets HTTP 200 and COURIER-001's scans (token blacked out) |
| `docs/week6/burp/burp-06-sqli-city.png`, `docs/week6/burp/burp-07-xss-city.png` | injection payloads in `city`, 200 with no extra rows |
| `docs/week6/burp/burp-08-xss-body-400.png` | script tag as tracking number, 400 validation |
| `docs/week6/burp/burp-09-security-headers.png` | nosniff, X-Frame-Options, Referrer-Policy, CSP |
| `docs/week6/burp/burp-10-admin-login.png`, `docs/week6/burp/burp-11-admin-cookie-flags.png` | admin login response; `Set-Cookie` with `secure; samesite=strict; httponly` |
| `docs/week6/burp/burp-12-tampered-exp.png`, `docs/week6/burp/burp-13-decoder.png` | Decoder: the token payload with `exp` changed; Repeater: the API answers 401 "invalid or has expired" (taken by the student) |
| `docs/week6/burp/burp-16-web-injection.png` | counter web app (logged in as a counter clerk): `<script>alert(1)</script>` in `branchCode`, 400; the response contains it HTML-encoded (`&lt;script&gt;`), never raw. The HTTP history in the same screenshot also lists the receipt requests (200, 404, 403) used for the cross-branch check (taken by the student) |
| `docs/week6/burp/burp-14-web-cookie-flags.png` | counter web app login (`POST /Account/Login`, 302): `Set-Cookie: __Host-ApexPost.Auth=...; path=/; secure; samesite=strict; httponly` (taken by the student) |

Role escalation on DELETE is shown in Burp Repeater (`burp-20`): a Courier token on `DELETE /api/v2/shipments/APX-99999999` (a well-formed number that does not exist, so nothing can change) gets **403 Forbidden**, which proves the role policy runs before the shipment lookup. An earlier attempt hung in the proxy; a later one with a malformed number such as `APX-DOES-NOT-EXIST` returns 404, because the route constraint rejects that format before authorization is reached. The "before the fix" IDOR response is shown in Burp Repeater (`burp-19`): the code from just before the fix (`c65d916^`) was built in a temp folder and run on loopback port 5199 beside the current code on 5198 (the vulnerable code was deliberately not brought back into the project, and nothing was written). With COURIER-002's token, `GET /api/v2/shipments/APX-95307009/scans` returned **HTTP 200 with COURIER-001's three scans** on the old code and **an empty list** on the new code; the shipment detail URL showed the same difference. The requests and responses are in `docs/week6/burp/idor-before-after-http.txt` (the same requests sent with curl; the Burp screenshot of the vulnerable response is `burp-19`). The five integration tests of the fix commit give a second proof: replayed against a temp copy of `c65d916^` all 5 fail, on the current code all 5 pass (`docs/week6/burp/idor-before-after-test-run.txt`). `burp-05` is the after-fix Burp result. No Burp scanner or Intruder run was done (not available in Community for scanning).


### 3.1 Authentication, JWT, partner key

| # | Request | Expected | Actual | Fix / re-test |
|---|---|---|---|---|
| 1 | `GET /api/v2/shipments` without token | 401 | 401 | n/a |
| 2 | Bearer `abc.def.ghi` | 401 | 401 | n/a |
| 3 | Valid token with payload edited (signature unchanged) | 401 | 401 | n/a |
| 4 | `alg: none` token, empty signature | 401 | 401 | n/a |
| 5 | `GET /api/v2/partner/shipments/{id}` without `X-Api-Key` | 401 | 401 | n/a |
| 6 | same with wrong key | 401 | 401 | n/a |
| 7 | `POST /dev/token` asking `Admin` for `COURIER-001` | 403 | 403 | n/a |
| 7a | `POST /auth/login`: wrong password, unknown e-mail, and a valid **non-administrator** (counter clerk) login | 401, identical body | 401 `Invalid e-mail or password.` for all three (`burp-17`) | n/a (F-14); first sent with curl, then repeated through Burp Repeater (`burp-17`) |
| 7b | `POST /auth/login` six times within a minute | 429 on the sixth | attempts 1-5: 401, attempts 6 and 7: **429** `Too Many Requests` (`burp-18`, Repeater) | rate limit policy `login` (F-14) |
| 8 | Correctly signed token whose `exp` is one hour in the past | 401 | 401 (automated test) | `ShipmentApiEndpointTests.PostShipment_WithExpiredToken_Returns401` |
| 9 | Valid token with `exp` edited to a past time in Decoder, sent from Repeater | 401 | 401 (`burp-12`, `burp-13`) | n/a; the edit also breaks the signature, so this shows tampering is rejected, not natural expiry (that is row 8) |

### 3.2 Role escalation and IDOR

| # | Request | Expected | Actual | Fix / re-test |
|---|---|---|---|---|
| 8 | Courier `POST /api/v2/shipments` | 403 | 403 | n/a |
| 9 | Courier `PUT` and `DELETE` on a shipment (tested on a **non-existent** but well-formed tracking number so nothing is changed; 403 before 404 proves the policy runs first) | 403 | 403 (`burp-20` for DELETE) | n/a |
| 10 | Admin uploads scans | 403 | 403 | n/a |
| 11 | COURIER-002 token, `GET /api/v2/shipments/APX-20251203/scans` (shipment scanned by other couriers) | only own scans (none) | **before fix: other couriers' scans returned** (3 of the tested shipments leaked) | `c65d916`. Re-test: 0 foreign scans for COURIER-002, Admin still sees 2 |
| 12 | Same on `/api/v1/...` and on shipment detail `scans[]` | same | same leak, same fix | covered by the integration tests |

### 3.3 Injection and XSS payloads

| # | Request | Expected | Actual |
|---|---|---|---|
| 13 | `?city=' OR 1=1--` | no extra rows | 200, `totalCount: 0` |
| 14 | `?city=Springfield';DROP TABLE Shipments--` | inert text | 200, `totalCount: 0`, table intact |
| 15 | `?status=' UNION SELECT NULL--` | rejected | 400 (enum binding) |
| 16 | `?city=<script>alert(1)</script>` | inert, JSON only | 200, `totalCount: 0`, `application/json` |
| 17 | `GET /api/v2/shipments/APX-1' OR 1=1--`, `<script>`, `..%2F..%2Fetc` | 404 | 404 ProblemDetails |
| 18 | `POST /api/v2/shipments` with `<script>` as tracking number | 400 | 400 with field errors |
| 19 | Broken JSON body | 400, no stack trace | 400 ProblemDetails, only parser message, trace id |

### 3.4 Headers and cookies

| Check | API | Admin |
|---|---|---|
| `X-Content-Type-Options: nosniff` | yes | yes |
| `X-Frame-Options: DENY` | yes | yes |
| `Referrer-Policy` | `strict-origin-when-cross-origin` | `no-referrer` |
| `Content-Security-Policy` | yes (stricter for Swagger UI) | **added in F-09** (was missing) |
| `Strict-Transport-Security` | not in Development (by design, F-13) | same |
| Cookie `apexpost.admin` | n/a | HttpOnly, Secure, SameSite=Strict (set in `Program.cs`; verify the Set-Cookie header in Burp) |
| Counter web app cookie `__Host-ApexPost.Auth` | n/a | HttpOnly, Secure, SameSite=Strict, `path=/` (`burp-14`) |
| `Server` header | **removed** (`AddServerHeader = false`, F-15; was `Kestrel`) | removed |

### 3.5 How to repeat in Burp (step by step)

1. Burp: Proxy > Proxy settings, listener `127.0.0.1:8080`. Open the built-in browser (Proxy > Open browser) or set the browser proxy.
2. Start the API with User Secrets set (`dotnet user-secrets` for `Jwt:SigningKey`, connection string), `ASPNETCORE_ENVIRONMENT=Development`.
3. Browse `https://localhost:54402/swagger`; accept the dev certificate in Burp's browser. Get a token: Repeater, `POST /dev/token` with `{"courierId":"COURIER-001","role":"Courier"}`.
4. Send `GET /api/v2/shipments` to Repeater; run rows 1 to 7 by editing the `Authorization` header (use the Decoder tab to edit the payload and set `alg` to `none`).
5. For IDOR, get a second token for `COURIER-002` and replay `GET /api/v2/shipments/{id}/scans` (row 11).
6. For injection, use Intruder or Repeater on the `city` and `status` query parameters (rows 13 to 16). Do not run active scans against anything that is not your own localhost.
7. Admin panel: Proxy the browser at `https://localhost:57601`, log in, and inspect the `Set-Cookie` header and response headers in HTTP history.
8. Screenshot each result (request and response panes) into `docs/week6/` using the names in the checklist.

## 4. Limits of this report

* Requests were sent from curl through the Burp proxy, not crafted by hand in Repeater; the results are the same requests either way.
* No authenticated Burp active scan was run (Community edition has none).
* Finding F-12 is mitigated, not fully fixed: list responses mask the phone, but a courier can still open any shipment by tracking number (a strict fix needs an assignment concept the domain does not have). F-03 is fixed in the code; the old demo value remains in early history.
