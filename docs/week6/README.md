# Week 6 evidence index

| Deliverable | File |
|---|---|
| SonarQube report and setup | `QUALITY-REPORT.md`, `docs/week6/SONARQUBE-SETUP.md`, `scripts/sonar-scan.ps1` |
| Security findings and Burp testing | `SECURITY-FINDINGS.md` |
| Debugging investigations | `DEBUGGING-LOG.md`, `tools/ApexPost.DebugLab` |
| Logging, telemetry, tracing | `OBSERVABILITY.md` |
| Courier client security | `MOBILE-SECURITY.md` |
| Admin panel | `ADMIN-PANEL.md`, `src/ApexPost.Admin` |

## Captured evidence (real runs, 2026-12-13)

The Admin panel images are headless-browser captures of the running panel. The `obs-*` and `debug-*` images are the real console output, log file and `dotnet-dump` output rendered to PNG (host name redacted, no tokens). They are not Visual Studio or Burp windows.

| File | What it shows |
|---|---|
| `admin-login.png`, `admin-home.png`, `admin-shipments.png` | login, dashboard, shipment list |
| `admin-create-validation.png` | 400 field errors (ProblemDetails) |
| `admin-created.png`, `admin-deleted.png` | create and delete (the test record was removed afterwards) |
| `admin-409-duplicate.png` | 409 conflict message |
| `admin-404-not-found.png` | 404 page |
| `admin-403-courier-rejected.png` | a non-admin ID is refused |
| `admin-session-expired.png` | expired-session redirect |
| `obs-console-log.png`, `obs-json-log-file.png`, `obs-trace-same-id.png` | request log, JSON file log, one trace id in the Admin log, API log and SQL spans |
| `debug-1-console-output.png`, `debug-2-allocation-output.png` | the defects reproduced (101 scans become 100; 11.8 GB vs 2.4 MB allocated) |
| `debug-3-dumpheap-stat.png`, `debug-3-gcroot.png` | `dumpheap -stat` and `gcroot` on a real dump (deleted afterwards) |

## Still to capture by hand

| File | What it must show |
|---|---|
| `burp-*.png` | Burp Suite was not installed on the machine used for this work, so there are no Burp screenshots. Follow SECURITY-FINDINGS.md section 3.5 and save `burp-no-token-401.png`, `burp-tampered-jwt-401.png`, `burp-idor-before-after.png`, `burp-sqli-city.png`, `burp-headers.png`, `burp-admin-cookie-flags.png` |
| `debug-1-conditional-breakpoint.png`, `debug-1-tracepoint-output.png`, `debug-2-diagnostic-tools.png` | Visual Studio breakpoint settings, tracepoint output and Diagnostic Tools window |

## Before committing screenshots

* Look at each image: no real names, no tokens in the Authorization header, no connection string, no user-secrets output.
* Blur or crop anything that is not fictional data.
* Never add `*.dmp`, `*.log`, `.env` or `appsettings.*.json` with real values.
