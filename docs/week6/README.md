# Week 6 evidence index

| Deliverable | File |
|---|---|
| SonarQube report and setup | `QUALITY-REPORT.md`, `docs/week6/SONARQUBE-SETUP.md`, `scripts/sonar-scan.ps1` |
| Security findings and Burp testing | `SECURITY-FINDINGS.md` |
| Debugging investigations | `DEBUGGING-LOG.md`, `tools/ApexPost.DebugLab` |
| Logging, telemetry, tracing | `OBSERVABILITY.md` |
| Courier client security | `MOBILE-SECURITY.md` |
| Admin panel | `ADMIN-PANEL.md`, `src/ApexPost.Admin` |

## Screenshots to capture (name the files exactly like this; they cannot be generated from the command line)

| File in `docs/week6/` | What it must show |
|---|---|
| `sonar-dashboard-before.png`, `sonar-dashboard-after.png` | SonarQube project overview, first scan and after the fixes; quality gate status visible |
| `sonar-gate-conditions.png` | Quality gate definition (new code conditions) |
| `burp-no-token-401.png`, `burp-tampered-jwt-401.png`, `burp-alg-none-401.png` | Repeater request and response panes (rows 1 to 4) |
| `burp-idor-before-after.png` | COURIER-002 token reading `/shipments/{id}/scans` (use the pre-fix commit for the "before" and the current one for "after") |
| `burp-sqli-city.png`, `burp-xss-payload.png` | rows 13 and 16 |
| `burp-headers.png`, `burp-admin-cookie-flags.png` | response headers and the `Set-Cookie` of the Admin login |
| `debug-1-conditional-breakpoint.png`, `debug-1-tracepoint-output.png` | DEBUGGING-LOG investigation 1 |
| `debug-2-diagnostic-tools.png`, `debug-2-cpu-concat.png` | investigation 2 |
| `debug-3-dumpheap-stat.png`, `debug-3-gcroot.png` | investigation 3 (terminal output of `dotnet-dump analyze`) |
| `obs-console-log.png`, `obs-json-log-file.png`, `obs-trace-same-id.png` | OBSERVABILITY.md: console log with TraceId, JSON log line, the same trace id in the Admin and API logs |
| `admin-login.png`, `admin-shipments.png`, `admin-create-validation.png`, `admin-403.png`, `admin-409.png`, `admin-session-expired.png` | Admin panel flows |

## Before committing screenshots

* Look at each image: no real names, no tokens in the Authorization header, no connection string, no user-secrets output.
* Blur or crop anything that is not fictional data.
* Never add `*.dmp`, `*.log`, `.env` or `appsettings.*.json` with real values.
