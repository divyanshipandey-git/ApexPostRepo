# Week 6 evidence index

| Deliverable | File |
|---|---|
| SonarQube report and setup | `QUALITY-REPORT.md`, `docs/week6/SONARQUBE-SETUP.md`, `scripts/sonar-scan.ps1` |
| Security findings and Burp testing | `SECURITY-FINDINGS.md` |
| Debugging investigations | `DEBUGGING-LOG.md`, `tools/ApexPost.DebugLab` |
| Logging, telemetry, tracing | `OBSERVABILITY.md` |
| Courier client security | `MOBILE-SECURITY.md` |
| Admin panel | `ADMIN-PANEL.md`, `src/ApexPost.Admin` |

## Captured evidence (real runs, 2026-12-13 and 2026-12-14)

Images are grouped by topic: `admin/` (admin panel), `burp/` (Burp Suite), `debugger/` (Visual Studio debugger and dump analysis), `observability/` (logs, traces, metrics) and `sonar/` (SonarQube).

The Admin panel images are headless-browser captures of the running panel. The `obs-*` and `debug-*` images are the real console output, log file and `dotnet-dump` output rendered to PNG (host name redacted, no tokens). The `burp-*` images and the three `debug-*` Visual Studio images are screenshots of the real Burp Suite and Visual Studio windows.

| File | What it shows |
|---|---|
| `admin/admin-login.png`, `admin/admin-home.png`, `admin/admin-shipments.png` | login, dashboard (KPI cards and charts), shipment list |
| `admin/admin-login-invalid.png` | wrong e-mail or password: the generic "Invalid e-mail or password." message |
| `admin/admin-create-validation.png` | 400 field errors (ProblemDetails) |
| `admin/admin-created.png`, `admin/admin-deleted.png` | create and delete (the test record was removed afterwards) |
| `admin/admin-409-duplicate.png` | 409 conflict message |
| `admin/admin-404-not-found.png` | 404 page |
| `admin/admin-403-courier-rejected.png` | a non-admin ID is refused |
| `admin/admin-session-expired.png` | expired-session redirect |
| `observability/obs-console-log.png`, `observability/obs-json-log-file.png`, `observability/obs-trace-same-id.png` | request log, JSON file log, one trace id in the Admin log, API log and SQL spans |
| `observability/obs-jaeger-trace.png` | the same Admin to API to SQL request in the Jaeger trace viewer (OTLP export) |
| `observability/obs-metric-uploaded.png`, `observability/obs-metric-output.png` | console exporter output of the custom metric `apexpost.scans.batch_size` |
| `sonar/sonar-quality-gate-definition.png`, `sonar/sonar-dashboard-gate-ok.png`, `sonar/sonar-baseline-vs-now-history.png` | the `ApexPost Gate` conditions, Passed under it, and the baseline-to-now measure history (technical debt included) |
| `debugger/debug-1-console-output.png`, `debugger/debug-2-allocation-output.png` | the defects reproduced (101 scans become 100; 11.8 GB vs 2.4 MB allocated) |
| `debugger/debug-3-dumpheap-stat.png`, `debugger/debug-3-gcroot.png` | `dumpheap -stat` and `gcroot` on a real dump (deleted afterwards) |
| `debugger/debug-3-api-dump.txt` | `clrthreads`, `clrstack` and `dumpheap -stat` from a dump of the **running API** (healthy: 23.4 MB heap, no leak; text output, dump deleted) |
| `debugger/debug-3-api-all-threads.txt` | `clrthreads` and `clrstack -all` of a second dump of the running API: all 15 managed threads read, all idle (no hang, no lock wait) |
| `debugger/debug-3-clrstack.txt` | `clrthreads`, `clrstack` on two threads, `dumpheap -stat` and `gcroot` from a second dump of the same lab (text output, no screenshot; the dump was deleted) |
| `debugger/debug-1-conditional-breakpoint.png`, `debugger/debug-1-tracepoint-output.png`, `debugger/debug-2-diagnostic-tools.png` | Visual Studio: breakpoint condition panel, tracepoint output (`batchCount=1 items=101`), Diagnostic Tools memory snapshot with `System.String` on top |
| `burp/idor-before-after-test-run.txt` | IDOR (F-07): the five fix tests fail on the code before the fix and pass now (text output; no vulnerable code was brought back into the project) |
| `burp/burp-01` to `burp/burp-14`, `burp/burp-16` to `burp/burp-19` | Burp Suite proxy history (see SECURITY-FINDINGS.md section 3); tokens and cookie values blacked out |

## Before committing screenshots

* Look at each image: no real names, no tokens in the Authorization header, no connection string, no user-secrets output.
* Blur or crop anything that is not fictional data.
* Never add `*.dmp`, `*.log`, `.env` or `appsettings.*.json` with real values.
