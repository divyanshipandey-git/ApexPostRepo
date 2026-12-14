# Week 6 talking points for the viva

Short answers to the questions the brief lists. Each points to where the evidence is.

## Security

* **SQL injection**: user input changing the meaning of a query. Defence: parameters (`ExecuteSqlInterpolated`, `SqlParameter`, SQL++ `$param`), never string concatenation. Proof: no concatenated SQL in the code; `CA2100` flags the demo on `week6-vuln-demo`; Burp rows 06/07 (`' OR 1=1--` returns no extra rows). See F-05, F-10.
* **XSS**: attacker script rendered in another user's browser. Defence: encode on output (Razor/Blazor do by default), never `Html.Raw`/`MarkupString` on input, plus a CSP. Admin panel CSP added in F-09; the inline `onclick` was moved to `confirm.js` so CSP can forbid inline script.
* **IDOR / broken object-level authorization (F-07)**: the API checked *who you are* (authentication) and *what role you have* but not *whose data this is*. A courier could read other couriers' scans by changing the URL. Fix: filter by the `courierId` claim in the service; fail closed if the claim is missing. Tests that fail on the old code prove it.
* **JWT**: signed (HMAC) not encrypted; the server validates signature, issuer, audience, expiry. `alg: none` and tampered payloads are rejected (Burp 02, 03). Secret rotated after it appeared in history (F-01).
* **Why rotating beats deleting**: a secret in public git history is public forever; removing it from HEAD does not help. Rotate, then optionally rewrite history. I rotated and did not rewrite shared history.
* **Where secrets live**: User Secrets / environment variables, never appsettings. Partner API keys are compared as SHA-256 hashes with `FixedTimeEquals` (no timing leak).
* **Cookies**: `HttpOnly` (script cannot read), `Secure` (HTTPS only), `SameSite=Strict` (not sent cross-site, mitigates CSRF). Burp 11. The JWT never reaches the browser; it stays in the encrypted server-side cookie.
* **Insecure storage on the courier client (F-08)**: Couchbase Lite Community cannot encrypt the file, so sensitive fields are AES-GCM encrypted with a key wrapped by DPAPI. GCM also detects tampering.
* **SAST vs DAST**: SAST reads source (SonarAnalyzer, CA rules); DAST attacks the running app (Burp). Each finds things the other cannot; the XSS demo was not caught by any analyzer.

## Quality

* **Quality gate**: pass/fail rule on *new code*. Mine failed on new-code coverage (16.7% < 80%); I report that instead of lowering the threshold.
* **Cyclomatic vs cognitive complexity**: number of paths vs how hard code is to read. `CounterSaleRequestValidator` went from 28 to at most 8 per method with characterization tests.
* **Bug vs vulnerability vs code smell vs hotspot**: wrong behaviour; exploitable weakness; maintainability problem; security-sensitive code needing review.
* **S8949** (cancellation token not passed) and **S6444** (regex without timeout, ReDoS) were real server findings; both fixed.

## Debugging

* **Conditional breakpoint vs tracepoint**: stop only when a condition is true vs log and continue. Used on the batching bug (101 scans become 100: integer division).
* **Diagnostic Tools**: memory and CPU over time and snapshots; string `+=` allocated 11.8 GB for 0.6 MB output, `StringBuilder` 2.4 MB.
* **Memory dump**: `dotnet-dump collect`, `dumpheap -stat` (which types), `gcroot` (who keeps it alive). A static event kept 100,000 listeners alive (208.8 MB to 0.3 MB after unsubscribing). Dumps contain secrets and are never committed.

## Observability

* **Logs / metrics / traces**: what happened / how much / where time went across services.
* **Structured logging**: named properties (`{CourierId}`), not formatted strings, so they can be queried. Masking enricher removes tokens and personal data before any sink.
* **Correlation vs trace id**: `X-Correlation-ID` is our own header; the W3C `traceparent` carries the trace and parent span across Admin to API to SQL. Same trace id appears in all three (evidence: `observability/obs-trace-same-id.png`).

## Admin panel

* **Static SSR vs interactive Blazor**: no SignalR circuit or WASM; each action is a normal request, which suits an admin tool and keeps the token on the server.
* **Why the panel only calls the API**: one place for validation and authorization; the panel cannot bypass rules.
* **Error handling**: ProblemDetails mapped to messages: 400 field errors, 401 redirect to login, 403 message, 404 page, 409 conflict with a reload hint.
* **Login**: e-mail and password are verified by the API (`POST /auth/login`, PBKDF2, same 401 for every failure, 5 attempts per minute per address); only Administrators get an Admin token, and the panel only starts a session for Admin tokens. Limits: no lockout, MFA or password reset.

## Honest limits to mention

* The gate failed once on new-code coverage and passed after the coverage tests; the 88.1 % figure covers only changes since the previous scan, overall coverage is about 60 % (see QUALITY-REPORT.md sections 7 and 9).
* Burp: proxy history from curl, no scanner (Community); the DELETE request hung through the proxy.
* The three Visual Studio debugger screenshots (conditional breakpoint, tracepoint, Diagnostic Tools) are real. The Diagnostic Tools snapshot shows live and dead objects, not total allocation; the 11.8 GB figure comes from the program's own counter (see DEBUGGING-LOG.md).
