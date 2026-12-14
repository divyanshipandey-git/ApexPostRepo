# Observability (Week 6, A5)

Everything below is shared by the API and the Admin panel through `src/ApexPost.Observability`
(`builder.AddApexPostObservability("<service>")` and `app.UseApexPostRequestLogging()`).
Telemetry is exported **locally to the console** (no cloud account is used).

## Logging conventions

| Rule | How it is enforced |
|------|--------------------|
| **Message templates, never string interpolation.** `_logger.LogInformation("Scan upload for {TrackingNumber}: Accepted={Accepted}", ...)` | `git grep -E 'Log(Information\|Warning\|Error)\(\s*\$"' -- src` returns nothing (checked in this branch). |
| **Structured properties** with stable names (`TrackingNumber`, `Accepted`, `StatusCode`) | Serilog JSON file sink (compact JSON) plus console sink. |
| **Enrichers**: `MachineName`, `Environment`, `Application`, `CorrelationId`, `TraceId`, `SpanId`, `CourierId` (identifier only) | `Enrich.WithMachineName()`, `WithProperty`, `TraceContextEnricher`, `CorrelationMiddleware`, `EnrichDiagnosticContext`. |
| **One request log line per request** | `UseSerilogRequestLogging` (template: `HTTP {RequestMethod} {RequestPath} responded {StatusCode} in {Elapsed} ms`). Query strings and headers are not logged. |
| **Levels and overrides from configuration** | `Serilog:MinimumLevel` in `appsettings.json` (`Default` Information; `Microsoft.AspNetCore`, EF commands, `HttpClient` Warning; `ApexPost` Debug). Change them without redeploying code. |
| **At least two sinks** | Console + rolling daily file `logs/apexpost-api-.log` (compact JSON, 14 files kept). `logs/` and `*.log` are git-ignored. |
| **Correlation id** | `X-Correlation-ID` is accepted when it matches `^[A-Za-z0-9_-]{8,64}$` (anything else is replaced, which prevents log forging); otherwise the W3C trace id is used. It is returned in the response header. |

## What is never logged

* Tokens: JWTs, `Authorization` headers, API keys, signing keys, passwords, connection-string secrets.
* Personal data: recipient name, phone, address, e-mail, scan notes, recipient signature, GPS coordinates.
* Request bodies and headers (the request log does not include them).

Enforcement (defence in depth):

1. **Do not log it** (convention and review).
2. **`SensitiveDataEnricher`** runs on every event, before any sink:
   * masks (`***`) any property whose *name* looks sensitive (`Password`, `ApiKey`, `access_token`, `Authorization`, `SigningKey`, `RecipientSignature`, `RecipientPhone`, `Notes`, ...), including members of destructured objects (`{@Request}`), sequences and dictionaries;
   * scrubs JWT-shaped text, `Bearer <x>` and `password=...;` fragments inside string *values*.
3. **Telemetry**: SQL text is parameterised (values never appear), HTTP client spans record the URL without the query string.

Proof: `tests/ApexPost.Observability.Tests` (15 tests), for example
`Destructured_objects_are_masked_member_by_member`, `Jwt_and_bearer_text_inside_values_is_scrubbed` and
`Request_log_has_correlation_and_trace_ids_and_never_the_bearer_token` (sends a request with a fake bearer token through a
real pipeline and asserts it is in no log event). Live check: after the runs below, `grep -E "eyJ[A-Za-z0-9_-]{10,}\."` over the API and Admin
console output finds 0 matches.

Known limit: the masker cannot clean free text inside an *exception message*; code must not put secrets into exceptions.

## Sample structured log (API, live run)

```
[18:54:26 INF] HTTP GET /api/v2/shipments responded 200 in 123.0879 ms
  {"CourierId": "ADMIN-001", "RemoteIp": "::1", "SourceContext": "Serilog.AspNetCore.RequestLoggingMiddleware",
   "CorrelationId": "8815cb65c92626a57e650cfc1cb87c6a", "MachineName": "<machine>", "Application": "ApexPost.Api",
   "Environment": "Development", "TraceId": "8815cb65c92626a57e650cfc1cb87c6a", "SpanId": "6969e06a1775631a"}
```

(`MachineName` shortened here. `Now listening on {address}` etc. come from the same pipeline.)

## Distributed tracing

Stack: OpenTelemetry (`AspNetCore`, `HttpClient`, `SqlClient` instrumentation) with the **console exporter**. .NET propagates
the W3C `traceparent` header automatically between `HttpClient` and ASP.NET Core.

One request, **Admin panel -> API -> SQL Server**, shipment list opened in the admin UI (trace id `8815cb65c92626a57e650cfc1cb87c6a`):

| Service | Span | Kind | Parent span |
|---------|------|------|-------------|
| Admin | `GET /shipments` | Server | (browser, none) |
| Admin | `GET` `https://localhost:54402/api/v2/shipments?*` | Client | the Admin server span |
| API | `GET api/v{version}/shipments` | Server | the Admin client span (`ec862868...`, taken from `traceparent`) |
| API | `SELECT [TrackedShipments]` (count) | Client (SQL) | API server span `6969e06a...` |
| API | `SELECT [t].[Id] ...` (page) | Client (SQL) | API server span `6969e06a...` |

The same trace id appears in the **Admin log line** and the **API log line** (`TraceId` property), so a log can be matched to its trace.

`traceparent` proof (sent by hand to the API, then found in its span output):

```
curl -X POST .../api/v2/shipments/APX-61000002/scans -H "traceparent: 00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01" ...
-> Activity.TraceId:      0af7651916cd43dd8448eb211c80319c
-> Activity.ParentSpanId: b7ad6b7169203331          (the parent id from the header)
```

### Custom span and metrics

* `ActivitySource` `ApexPost.Api`: span **`scans.upload`** in `ScanUploadService` (tags `apexpost.scan.batch_size`, `apexpost.scan.accepted`), a child of the HTTP span and the parent of the SQL spans.
* Metrics (Meter `ApexPost.Api`): counter **`apexpost.scans.uploaded`** (tag `outcome` = accepted / duplicate / rejected) and histogram **`apexpost.scans.batch_size`**, exported every 30 s.

```
Metric Name: apexpost.scans.uploaded, Description: Scans processed by the upload endpoint, by outcome., Unit: {scan}, Metric Type: LongSum
Metric Name: apexpost.scans.batch_size, Description: Number of scans per upload batch., Unit: {scan}, Metric Type: Histogram
```

## Configuration

```jsonc
"Serilog": {
  "MinimumLevel": { "Default": "Information", "Override": { "Microsoft.AspNetCore": "Warning", "ApexPost": "Debug" } },
  "WriteTo": [ { "Name": "Console" }, { "Name": "File", "Args": { "path": "logs/apexpost-api-.log", "rollingInterval": "Day" } } ]
},
"Telemetry": { "Exporter": "console" }   // "none" switches the exporters off (the tests do this)
```

Environment overrides use the usual form, e.g. `Serilog__MinimumLevel__Default=Debug`.

## Evidence (docs/week6/)

| File | Shows |
|------|-------|
| `docs/week6/observability/obs-console-log.png` | Structured request log lines in the console, with `TraceId` and `CorrelationId` |
| `docs/week6/observability/obs-trace-same-id.png` | The same trace id in the Admin log line and the API log line |
| `docs/week6/observability/obs-json-log-file.png` | The JSON log file written to `logs/` |
| `docs/week6/observability/obs-metric-uploaded.png` | Console exporter output of the custom counter `apexpost.scans.uploaded` after one upload of two scans to a real shipment: `outcome: accepted` 1 (the Delivered scan without a signature was rejected; earlier test uploads that failed validation are in the same counter: `rejected` 5) |
| `docs/week6/observability/obs-jaeger-trace.png` | **Trace viewer.** The same request in Jaeger (OTLP export): `ApexPost.Admin` GET, the typed-client call, `ApexPost.Api` `GET api/v{version:apiVersion}/shipments` and its SQL `SELECT [TrackedShipments]` spans in one trace (29 spans, 2 services); the trace id was also in the Admin and API log lines |
| `docs/week6/observability/obs-metric-output.png` | Console exporter output of the custom histogram `apexpost.scans.batch_size` (Sum 2, Count 1 after one upload of two scans) |

## Which applications log and trace

| Application | Serilog + masking | OpenTelemetry | Log file |
|-------------|-------------------|---------------|----------|
| `ApexPost.Api` | yes | yes (SQL spans too) | `logs/apexpost-api-.log` |
| `ApexPost.Admin` | yes | yes | `logs/apexpost-admin-.log` |
| `ApexPost.Web` (counter app) | yes (added in week 6 final improvements) | yes (SQL spans too) | `logs/apexpost-web-.log` |

The Web app keeps its own `CorrelationIdMiddleware` (the audit filter and the error pages read its id), so it calls
`UseApexPostRequestLogging(addCorrelationMiddleware: false)`: it adds only the structured request log line. A test
(`WebApp_uses_serilog_and_returns_a_correlation_id`) checks that Serilog is registered and the header is returned.

Telemetry destination: the OpenTelemetry **console exporter** by default, and an **OTLP exporter** for a trace viewer
(`Telemetry:Exporter` = `otlp`, `Telemetry:OtlpEndpoint`, default `http://localhost:4317`). The screenshot above was taken with a local
Jaeger container (`docker run -d --name apex-jaeger -p 16686:16686 -p 4317:4317 jaegertracing/all-in-one:1.62.0`, UI at
`http://localhost:16686`) and the API and Admin started with `Telemetry__Exporter=otlp`. Azure Application Insights was not used:
the brief asks for Application Insights **or** OpenTelemetry, and cloud infrastructure is out of scope, so OpenTelemetry was chosen.
