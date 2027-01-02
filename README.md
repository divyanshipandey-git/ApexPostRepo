# ApexPost Counter Platform

ASP.NET Core MVC counter platform for ApexPost Logistics. The Week 3 implementation preserves the Week 2 business workflows and uses SQL Server as the Web application's persistent runtime data source.

## Prerequisites

- .NET 10 SDK
- Visual Studio 2026 or a compatible editor
- Git

## Build and test

```powershell
dotnet --info
dotnet restore ApexPost.sln
dotnet build ApexPost.sln --no-restore
dotnet test ApexPost.sln --no-restore
```

The SQL Server integration tests are opt-in. Set `APEXPOST_SQL_TEST_CONNECTION` to a LocalDB connection string with a catalog prefix of `ApexPost_SqlIT_` to include them. The fixtures create uniquely named temporary databases, apply migrations, and clean them up automatically. Do not point the variable at `ApexPostDb` or another persistent database.

```powershell
$env:APEXPOST_SQL_TEST_CONNECTION = "Server=(localdb)\MSSQLLocalDB;Database=ApexPost_SqlIT_Local;Trusted_Connection=True;MultipleActiveResultSets=true;Encrypt=False"
dotnet test ApexPost.sln --no-restore
```

AI usage declaration: see [AI-USAGE.md](AI-USAGE.md)


Run the web application:

```powershell
dotnet run --project src/ApexPost.Web
```

The Web application uses SQL Server as its only runtime business-data source.

## Running the tests

One command, no manual setup (no SQL Server, no network, no secrets needed):

```powershell
dotnet test ApexPost.sln
```

In Visual Studio / VS Code every test shows up in **Test Explorer** (xUnit). To run one project: `dotnet test tests/ApexPost.UnitTests`; one class or test: `dotnet test --filter "FullyQualifiedName~HeavyParcelSurchargeTests"`.

### Last full run

Measured on 2026-12-14 with `dotnet test ApexPost.sln` and **no** SQL Server connection configured:

| Project | Level | Passed | Skipped | Failed |
|---|---|---:|---:|---:|
| `ApexPost.UnitTests` | unit, Moq, fake `HttpMessageHandler`, TDD | 283 | 0 | 0 |
| `ApexPost.IntegrationTests` | SQLite repositories, API through `WebApplicationFactory` | 51 | 0 | 0 |
| `ApexPost.Specs` | Reqnroll BDD: 8 features (API level: shipments; service level: scan sync, money orders, inventory, staff sign-in) | 71 | 0 | 0 |
| `ApexPost.Domain.Tests` | unit | 330 | 0 | 0 |
| `ApexPost.Application.Tests` | unit + file persistence + opt-in SQL Server | 195 | 22 | 0 |
| `ApexPost.Api.Tests` | unit (incl. administrator sign-in, the account lockout and phone masking) | 63 | 0 | 0 |
| `ApexPost.Courier.Offline.Tests` | real Couchbase Lite on a temp folder | 60 | 0 | 0 |
| `ApexPost.Web.IntegrationTests` | MVC pipeline + opt-in SQL Server | 87 | 5 | 0 |
| `ApexPost.Admin.Tests` | Admin panel (typed client wrapper, login endpoint, dashboard stats, chart components) | 36 | 0 | 0 |
| `ApexPost.Observability.Tests` | log masking, telemetry setup | 15 | 0 | 0 |
| **Total** | | **1191** | **27** | **0** |

**About the 27 skipped tests.** They are *environment-dependent*, not failures. 22 are in `ApexPost.Application.Tests` and 5 in `ApexPost.Web.IntegrationTests`;
all of them need a real SQL Server (LocalDB) and are marked with the skip reason "Set APEXPOST_SQL_TEST_CONNECTION to run ...". When SQL Server is
not available, or the variable is not set, xUnit reports them as *Skipped* and the run still ends with **0 failed**. Setting the variable
(see "Build and test" above) runs them: the whole solution then gives **1218 passed, 0 skipped, 0 failed** (measured 2026-12-15).
The two older evidence files are [docs/evidence/test-run-with-sqlserver.txt](docs/evidence/test-run-with-sqlserver.txt) and [docs/evidence/test-run.txt](docs/evidence/test-run.txt) (Week 5; they predate the Week 6 projects, so their totals are lower).

### Code coverage (evidence, not a target)

```powershell
dotnet test ApexPost.sln --collect:"XPlat Code Coverage" --results-directory cov
```

`coverlet.collector` is referenced by the test projects. Line coverage of the production assemblies (generated code, EF migrations and the NSwag client excluded, results of all test projects merged) is in [docs/evidence/coverage-summary.md](docs/evidence/coverage-summary.md); read it together with section 12 of [TESTING-STRATEGY.md](TESTING-STRATEGY.md), which says where the suite is blind.

### Continuous integration and branches

* `.github/workflows/tests.yml` runs `dotnet test ApexPost.CI.slnf` on every push and pull request (Windows runner, no SQL Server, no secrets). The filter leaves out the MAUI app, because the runner has no MAUI workload; `ApexPost.sln` includes it and needs the workloads from the Branch app section.
* The default branch of this repository is **`master`** (the lab text says `main`). `week5-testing` was merged into it by pull request #12, and the completion work by #13; the `RED`/`GREEN`/`REFACTOR` commits are visible with `git log --grep="^RED\|^GREEN\|^REFACTOR"`.
* Test run evidence: the raw runner output is `docs/evidence/test-run.txt`, and [docs/evidence/test-run-summary.svg](docs/evidence/test-run-summary.svg) is a picture rendered from that log (it is not a Visual Studio screenshot; Test Explorer shows the same tests). See also [SUBMISSION-NOTE.md](SUBMISSION-NOTE.md).

### Test documents

* [TESTING-STRATEGY.md](TESTING-STRATEGY.md): risk map, pyramid, framework choice, review of every existing test class, data access strategy, what is not tested, reflection.
* [docs/TESTING-DIAGRAMS.md](docs/TESTING-DIAGRAMS.md): diagrams of the strategy, TDD cycle, BDD flow and data-access choices (picture: [docs/testing-strategy-diagram.svg](docs/testing-strategy-diagram.svg)).
* [TDD-LOG.md](TDD-LOG.md): the heavy parcel surcharge built test-first. `git log --grep="^RED\|^GREEN\|^REFACTOR"` shows the cycle.
* [COPILOT-LOG.md](COPILOT-LOG.md): AI-assisted drafts, review decisions, and the three deliberate-breakage proofs (`docs/evidence/`).

Notes: the API DTO rule for `PATCH .../status` is stricter than the domain rule (a `reason` is required for `Delivered` as well as `Failed`); the integration tests use a fake, test-only JWT signing key that exists only inside the test process.

## API Documentation: OpenAPI vs Swagger UI

`src/ApexPost.Api` is an `[ApiController]` Web API (attribute routing, a `tracking` route constraint, DataAnnotations as the only validation source). It produces its API description with **one generator only: the built-in `Microsoft.AspNetCore.OpenApi`**. Swashbuckle's generator, `NSwag.AspNetCore` and the old `Microsoft.AspNetCore.Mvc.Versioning` package are not used.

### OpenAPI documents (built-in .NET)
- **Endpoints**: `/openapi/v1.json` and `/openapi/v2.json` (one document per API version, named after the Asp.Versioning ApiExplorer group `v1` / `v2`).
- **Registered by**: `AddOpenApi("v1")` and `AddOpenApi("v2")` + `MapOpenApi()` in `Program.cs`; document/operation transformers live in `src/ApexPost.Api/OpenApi/ApiDocuments.cs` (title, version taken from the group, JWT bearer scheme, API key scheme, deprecation flags).
- **Purpose**: machine-readable contract for code generation and CI.
- **v1 is deprecated** (`[ApiVersion("1.0", Deprecated = true)]`): every v1 operation is marked `deprecated: true`, v1 responses carry `Deprecation: true` and a `Sunset` header (2027-07-01), and every response reports `api-supported-versions` / `api-deprecated-versions`.
- **v2 returns different data**: the v2 actions call the v2 service methods and return the nested `recipient` and `latestScan` shape; v1 returns the flat shape.

### Swagger UI (viewer only)
- **Endpoint**: `/swagger` (Development/Staging only), from `Swashbuckle.AspNetCore.SwaggerUI`.
- Swagger UI does **not** generate anything; its version dropdown points at `/openapi/v1.json` and `/openapi/v2.json`.

| Aspect | OpenAPI documents | Swagger UI |
|--------|-------------------|------------|
| **Audience** | Machines (code gen, CI/CD) | Humans (developers, QA) |
| **Source** | Built-in `Microsoft.AspNetCore.OpenApi` | Reads the OpenAPI documents |
| **Availability** | Development/Staging | Development/Staging only |

### Contracts and the client SDK
The committed `contracts/v1.json` and `contracts/v2.json` must be **exported from the running API**, not edited by hand:

```powershell
dotnet run --project src/ApexPost.Api --launch-profile https   # terminal 1 (secrets configured, see below)
./scripts/Export-Contracts.ps1                                   # terminal 2: writes contracts/v1.json + v2.json
./scripts/Generate-Client.ps1                                    # NSwag: contracts/v2.json -> src/ApexPost.Client/ApexPost.Client.cs
```

(`scripts/export-contracts.sh` and `scripts/generate-client.sh` do the same on bash.) The generated `src/ApexPost.Client/ApexPost.Client.cs` is committed and compiled into `ApexPost.Client`; `tools/ApexPost.Client.Consumer` makes real HTTP calls through that client.

> **Contracts.** `contracts/v1.json` and `contracts/v2.json` were exported from the running API and the client was regenerated from `v2.json`. Re-run the export and generate scripts after every API change (the PowerShell script needs PowerShell 7; `curl` against `/openapi/{v}.json` is equivalent).

### API configuration and secrets (nothing secret is committed)
`appsettings.json` contains no connection string, signing key or API key. Configure them with user-secrets:

```powershell
cd src/ApexPost.Api
dotnet user-secrets set "ConnectionStrings:ApexPost" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostApi;Trusted_Connection=True;Encrypt=False"
dotnet user-secrets set "Jwt:SigningKey" "<at least 32 random characters>"
dotnet user-secrets set "PartnerApiKey" "<random partner key>"   # or one key per partner: "PartnerApiKeys:AcmeCo"
```

Environment variables work too (`Jwt__SigningKey`, `ConnectionStrings__ApexPost`, `PartnerApiKey`). The API refuses to start without `Jwt:SigningKey`. In Development, `/dev/token` only answers local requests and only for the ids listed under `DevTokens:CourierIds` / `DevTokens:AdminIds` in `appsettings.Development.json`.

See [VERSIONING.md](VERSIONING.md) for the versioning strategy, [API-NOTES.md](API-NOTES.md) for the endpoint reference, [SECURITY.md](SECURITY.md), [RESILIENCE.md](RESILIENCE.md) and [OFFLINE-DESIGN.md](OFFLINE-DESIGN.md).

The Web application uses SQL Server as its only runtime business-data source. JSON repositories remain for isolated legacy tests and for the explicit read-only preview/initial-import workflow; Web startup does not register them and does not fall back to JSON if SQL Server is unavailable. No production data is included in source control.

## SQL Server development setup

Install .NET 10 and SQL Server LocalDB (or provide a SQL Server connection string). Configure the Development connection string in user-secrets; the application fails at startup with a setup message if it is missing:

```powershell
dotnet user-secrets set "ConnectionStrings:ApexPost" "Server=(localdb)\MSSQLLocalDB;Database=ApexPostDb;Trusted_Connection=True;MultipleActiveResultSets=true;Encrypt=False" --project src/ApexPost.Web
```

Create/update the database explicitly. The Web application does not run migrations on startup and does not call `EnsureCreated`:

```powershell
dotnet ef database update --project src/ApexPost.Infrastructure --startup-project src/ApexPost.Web
```

The generated idempotent deployment script is [database/schema/ApexPostDb-idempotent.sql](database/schema/ApexPostDb-idempotent.sql). The [database guide](database/README.md) explains SQL file ownership, execution order, and verification. To run the Web app after migrations:

```powershell
dotnet run --project src/ApexPost.Web
```

The root [SQL guide](sql/README.md) indexes the canonical reporting queries and procedures and provides transaction and blocking demonstrations. Scripts with SQLCMD `:r` directives must be run in SQLCMD mode from the repository root.

### Week 3 verification index

- [Complete Week 3 documentation](docs/WEEK3-COMPLETE-DOCUMENTATION.md)
- [Current SQL/application ADRs](docs/adr/README.md)
- [SQLCMD scripts and least-privilege guidance](sql/README.md)

Historical Week 3 gap analyses and process records are retained under `docs/`; the links above identify the current implementation and verification entry points.

Provision the four fictional, SQL-backed local role accounts with the guarded tool documented in the [database testing guide](database/README.md). Passwords are generated into user-secrets and are never printed by the tool or stored in source control.

Check database rows using SQL Server Object Explorer or `sqlcmd`, for example:

```sql
SELECT COUNT(*) AS BranchCount FROM dbo.Branches;
SELECT COUNT(*) AS StaffCount FROM dbo.Staff;
SELECT COUNT(*) AS ProductCount FROM dbo.Products;
SELECT COUNT(*) AS TransactionCount FROM dbo.CounterTransactions;
```

### JSON source preview and import

Keep the original JSON directory unchanged. Preview it before importing, then use the separate import command after migrations. The importer is read-only against its source and repeatable for the same source fingerprint:

```powershell
dotnet run --project tools/ApexPost.DemoSeed -- --import-preview --data-directory C:\Path\To\JsonSource
dotnet run --project tools/ApexPost.DemoSeed -- --import-json --data-directory C:\Path\To\JsonSource
```

The full import only accepts a source snapshot when the target database is empty or the same fingerprint was already imported. If an existing SQL database contains a different business snapshot, do not rerun or merge the full import. The existing historical audit file can be imported separately and repeat-safely without changing business rows:

```powershell
dotnet run --project tools/ApexPost.DemoSeed -- --import-audit-jsonl --data-directory App_Data
```

This command imports only validated entries from `audit.jsonl`, writes an import-ledger record, and does not run during Web startup. The four initially empty operational tables—`IdentityVerifications`, `MoneyOrders`, `Shipments`, and `StockMovements`—are populated by their supported workflows, not artificial seed records. See the [Week 3 complete documentation](docs/WEEK3-COMPLETE-DOCUMENTATION.md) for the latest observed counts and read-only SSMS verification queries.

For isolated synthetic testing only, the tool can create a separate JSON source with 5 branches, 20 staff, 30 products and 200 explicitly synthetic transactions using `--demo-json-200 --data-directory <new-empty-directory>`. Configure `DemoData:Password` through user-secrets (or `APEXPOST_DEMO_DATA_PASSWORD` for the current shell); the generator has no built-in password. These records are test/demo data, never historical production evidence. The importer does not edit source files or import automatically at Web startup.

## Configuration and secrets

Never commit API keys or passwords. Configure development-only secrets with user-secrets after initializing the Web project:

```powershell
dotnet user-secrets set "Integration:ApiKey" "<local-development-key>" --project src/ApexPost.Web
dotnet user-secrets set "Integration:AllowedOrigin" "https://<approved-courier-widget-origin>" --project src/ApexPost.Web
```

The Web project already has a `UserSecretsId`; `dotnet user-secrets init` is only needed if that project setting is removed.

Configure `Integration:AllowedIps` as an array in environment configuration for the courier partner's observed client addresses. The API key is required for `POST /api/integrations/courier/shipments/{shipmentId}/status`; the request JSON is `{ "status": "In transit" }`. A successful response contains `shipmentId`, `status`, and `receivedAtUtc`. The route also enforces the configured IP allowlist and partner rate limit. CORS allows the configured browser origin; it does not authenticate callers. See [DESIGN.md](DESIGN.md) for reverse-proxy/IP trust details.

The administrator staff-management page also requires an IP allowlist. Configure `Security:AdminAllowedIps` as an array for trusted administrator client IPs. For local PowerShell development, for example:

```powershell
$env:Security__AdminAllowedIps__0 = "127.0.0.1"
```

Sample courier status request (replace the shipment ID and provide the configured secret through the environment):

```powershell
$headers = @{ "X-Api-Key" = $env:APEXPOST_INTEGRATION_API_KEY; "Content-Type" = "application/json" }
Invoke-RestMethod -Method Post -Uri "https://localhost:5001/api/integrations/courier/shipments/SHP-EXAMPLE/status" -Headers $headers -Body '{"status":"In transit"}'
```

The staff MVC inventory inquiry is at `/Inventory/Index`; catalogue details are at `/Products`. Administrators can set a fixed unit price for a product category at `/Products/PriceRevision`; this is the current assumed price-revision business rule. Branch Managers and Administrators can adjust SQL-backed stock at `/Stock`. Staff administration is at `/Staff` and requires `Security:AdminAllowedIps`. Counter sales are created at `/Transactions/Create`; shipment, money-order, identity, transaction, payment, inventory, reporting, and audit persistence use SQL Server repositories in the running Web application. Voids and full refunds require an authorized manager/administrator and a reason; eligible retail stock is restored in the same database transaction with a unique reversal movement to prevent duplicate restoration. These workflows do not cancel shipments or money orders and do not call a payment provider. Shipping rates and tax values in `appsettings.json` are illustrative configuration and must be replaced with approved values before operational use. Successful sales use receipt redirects; receipt shipment links use the shipment service-line reference. The dashboard is `/`, reports are at `/Reports`, and transaction review is at `/Transactions`. Courier tracking and notifications remain simulations. The product cache is scoped to the SQL-backed repository lifetime.

### Daily sales and reports

Use an authorized Branch Manager, Auditor, or Administrator account and open `/Reports`. Select a UTC report date, select a branch (Auditors and Administrators can choose any branch or all branches; Branch Managers remain restricted to their home branch), and enter a non-negative low-stock threshold from 0 to 100000. The screen shows retail, services, and overall daily sales totals, low-stock SKUs and quantities, shipping counts grouped by zone/service, and (for Auditors/Administrators) branch-level money-order and verification counts. Empty results show an explicit no-records message; reports do not generate synthetic activity. Procedure/query invocation examples are under [database/queries](database/queries/).

The remediation intentionally excludes Couchbase, `ApexPost.CounterTerminal`, offline-first behavior, synchronization, SyncInbox/outbox, and conflict-resolution workflows. See the [Week 3 complete documentation](docs/WEEK3-COMPLETE-DOCUMENTATION.md) for implemented status and remaining evidence gaps.

## Architecture

- `ApexPost.Domain`: business entities, value objects, aggregates, domain rules and domain events. No framework or infrastructure references.
- `ApexPost.Application`: use cases, DTOs, repository/service abstractions and orchestration. References Domain.
- `ApexPost.Infrastructure`: SQL Server repositories, EF Core persistence and the explicit JSON import/legacy test adapters. Implements Application abstractions.
- `ApexPost.Web`: MVC controllers, Razor views, authentication, middleware and filters. Composition root references Application and Infrastructure.
- `tests/`: domain/application unit tests and web integration tests.

See [DESIGN.md](DESIGN.md) and [docs/adr](docs/adr/).

The SQL schema, migrations, import boundary, persistence status, and remaining performance limitations are recorded in [DESIGN.md](DESIGN.md) and [docs/WEEK3-COMPLETE-DOCUMENTATION.md](docs/WEEK3-COMPLETE-DOCUMENTATION.md). See the [database testing and access guide](database/README.md) for LocalDB connection, migration, query, and safe test instructions.

## Git workflow

Create short-lived feature branches from `main`, make small commits, run build/tests, and open a pull request. Merge only reviewed, passing work. Keep secrets and local runtime data out of source control.

## Status

The current implementation includes branch dashboards and repository-backed reports, staff administration, product catalogue and stock adjustments, shipping-label preview, staff cookie authentication, courier parcel-status integration, mixed counter sales, transaction-linked money orders and identity checks, authorized void/full-refund workflows, cached reflection validation, the C# 14 extension-member/`field` examples, and a `ValueTask` product cache. The label preview is not carrier-ready because shipments do not yet capture a recipient postal address; courier tracking and payment settlement remain simulations. See [docs/RUBRIC-CHECKLIST.md](docs/RUBRIC-CHECKLIST.md) for requirement-level evidence and remaining operational gaps.

### Courier client and OpenAPI version
- Courier domain model and repository port: `src/ApexPost.Courier.Domain`; Couchbase Lite implementation: `src/ApexPost.Courier.Offline`.
- The courier client is the .NET console app `src/ApexPost.Courier.Console` (stand-in for the MAUI app; see [SECURITY.md](SECURITY.md)). The Part A harness is `tools/ApexPost.Courier.Offline.Console`.
- The built-in generator is configured to emit **OpenAPI 3.0** (`options.OpenApiVersion`) so NSwag can generate the client; `nswag run nswag.json` regenerates `src/ApexPost.Client` from `contracts/v2.json`, and `scripts/Export-Contracts.ps1` refreshes `contracts/` from the running API.

## Week 6: Admin panel (Blazor, static SSR)

`src/ApexPost.Admin` is a frontend-only admin panel that talks to the API through the typed client. Details and decisions: [ADMIN-PANEL.md](ADMIN-PANEL.md).

```powershell
dotnet run --project src/ApexPost.Api --launch-profile ApexPost.Api   # terminal 1, https://localhost:54402
dotnet run --project src/ApexPost.Admin                                # terminal 2, https://localhost:57600
```

Sign in with the e-mail and password of an Administrator from the staff table (for example the imported demo administrator `administrator04@example.test` and the demo password you set). The API base address is `Api:BaseUrl` (`Api__BaseUrl` as an environment variable).
Tests: `dotnet test tests/ApexPost.Admin.Tests`.

### Week 6: known limitations (stated openly)

* **Cognitive complexity:** 0 S3776 findings are open in the last scan (rule on, threshold 15); the last four (`tools/ApexPost.Courier.Offline.Console`, `tools/ApexPost.DemoSeed`, `TransactionsController.Create`) were refactored in the final round. See QUALITY-REPORT.md section 13.
* **Admin sign-in:** rate-limited (5 attempts per minute per address) and **locked per e-mail for 15 minutes after 5 failed attempts**; **no multi-factor sign-in and no password reset** are built (not required by the brief; ADMIN-PANEL.md, "Limitations").
* **Telemetry:** OpenTelemetry (console exporter, optional OTLP). The brief allows Application Insights or OpenTelemetry; OpenTelemetry was chosen and no Azure resource is used (cloud infrastructure is out of scope).
* **Tests:** the 27 SQL Server tests are skipped unless `APEXPOST_SQL_TEST_CONNECTION` is set (see "Last full run").

### Week 6: logging, tracing and the evidence documents

| Topic | Where |
|---|---|
| Quality (SonarQube, Docker) | [QUALITY-REPORT.md](QUALITY-REPORT.md), [docs/week6/SONARQUBE-SETUP.md](docs/week6/SONARQUBE-SETUP.md), `scripts/sonar-scan.ps1` |
| Security findings and Burp testing | [SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) |
| Debugging investigations | [DEBUGGING-LOG.md](DEBUGGING-LOG.md), `tools/ApexPost.DebugLab` |
| Logging, telemetry, distributed trace | [OBSERVABILITY.md](OBSERVABILITY.md) |
| Courier client security | [MOBILE-SECURITY.md](MOBILE-SECURITY.md) |
| Screenshots and evidence index | [docs/week6/README.md](docs/week6/README.md) |

**Run the quality scan** (Docker Desktop needed; the token is read from the environment, never stored):

```powershell
docker run -d --name sonarqube -p 9000:9000 sonarqube:community      # first login admin / admin, then change it
$env:SONAR_TOKEN = "<token from My Account > Security>"
./scripts/sonar-scan.ps1                                              # http://localhost:9000/dashboard?id=ApexPost
```

**Run the logs and traces.** Serilog writes to the console and to `logs/apexpost-*.log` (compact JSON, git-ignored). OpenTelemetry
exports spans and metrics to the console (`Telemetry:Exporter`). Start the API and the Admin panel as above, open a page, then
search both consoles for the same `CorrelationId` / `Activity.TraceId`. Sensitive fields (tokens, passwords, phone numbers) are masked.

**Repeat the Burp tests.** Start the API, point Burp's proxy (`127.0.0.1:8080`) at it, and send the requests in
[SECURITY-FINDINGS.md](SECURITY-FINDINGS.md) section 3. Localhost only. User secrets must hold `Jwt:SigningKey`.

**Dump files, logs, tokens and `.env` files are git-ignored and must never be committed.**

## Weeks 7 and 8: ApexPost Branch App (.NET MAUI)

`src/ApexPost.Branch` is the branch staff app for Android and Windows (design and decisions: [MAUI-DESIGN.md](MAUI-DESIGN.md), screenshots: [docs/week7-8/](docs/week7-8/README.md)). It references only the typed client `ApexPost.Client`.

**One-time setup:** the MAUI workloads for the .NET 10 SDK (`dotnet workload install maui-windows maui-android`, from an administrator terminal); for Android also the Android SDK, JDK 21 and an emulator.

**Sign-in:** an active Administrator of the API (the demo administrator and the demo password you set; nothing is stored in the repository). The token stays in memory.

| Platform | Start the API | App base address (one place: `Platforms/<platform>/ApiAddress.<platform>.cs`) |
|---|---|---|
| Windows | `dotnet run --project src/ApexPost.Api --launch-profile ApexPost.Api` | `https://localhost:54402/` |
| Android emulator | `dotnet run --project src/ApexPost.Api --no-launch-profile --urls http://localhost:54403` (HTTP only, because the emulator does not trust the development certificate; set `ASPNETCORE_ENVIRONMENT=Development` first) | `http://10.0.2.2:54403/` (the emulator name for the PC; cleartext is allowed for that address only) |

```powershell
dotnet build src/ApexPost.Branch -f net10.0-windows10.0.19041.0
dotnet run --project src/ApexPost.Branch -f net10.0-windows10.0.19041.0     # Windows
dotnet build src/ApexPost.Branch -t:Run -f net10.0-android                  # Android (emulator already started)
```

To use the sample data instead of the API, switch the line marked SWITCH in `src/ApexPost.Branch/App.xaml.cs`.

## Week 9: Branch Operations Toolkit

Repository: https://github.com/divyanshipandey-git/ApexPostRepo (Week 9 work is on branch `week9-branch-ops` and is delivered by pull request).

Design, route table and permission flows: [WEEK9-DESIGN.md](WEEK9-DESIGN.md). The API is unchanged. Extra packages: CommunityToolkit.Mvvm, CommunityToolkit.Maui, ZXing.Net.Maui.Controls.

* **Run on Android** (camera and location need an emulator with a camera and a location, or a phone): start the API and the app as in the table for weeks 7 and 8. The camera and location are asked for when a screen needs them.
* **Windows:** every screen opens; where there is no camera the scanner offers a typed tracking number, and device features that are missing show a message instead of failing.
* **Theme:** Settings, Theme: System, Light or Dark (System follows the device while the app is open).
* **CSV import:** import [samples/shipments.csv](samples/shipments.csv) from the dashboard tile. It has 14 rows: valid rows, and rows with a bad tracking number, a zero weight, a missing name, a number repeated inside the file and a declared value that is not a number. A 409 per row appears when a tracking number already exists, so import the file twice, or create `APX-90000001` first.
* Screenshots and evidence: [docs/week9/](docs/week9/README.md).

## Week 10: Offline counter, push alerts and legacy migration

Repository: https://github.com/divyanshipandey-git/ApexPostRepo. The Branch app and API work is on branch `week10-offline-push-migration` (delivered by pull request); the raw Upgrade Assistant output is on branch `week10-ua-automated`.

Design, diagrams, the OWASP table and service lifetimes: [WEEK10-DESIGN.md](WEEK10-DESIGN.md). Migration: [MIGRATION-ASSESSMENT.md](MIGRATION-ASSESSMENT.md). My own decisions: DECISIONS-W10.md. Evidence (screenshots and logs): `docs/week10/`.

Extra packages (Branch app): Couchbase.Lite 4.1.3, Plugin.Firebase.Core 4.2.0 and Plugin.Firebase.CloudMessaging 4.0.1 (Android only). Courier app: CommunityToolkit.Maui and CommunityToolkit.Mvvm.

### Database migration (new tables)

The API needs the new `Intakes` and `IdempotencyKeys` tables and the row version on `TrackedShipments`. Apply the migration with a connection string from your own configuration (user secrets or `APEXPOST_SQL_CONNECTION`), never a committed one:

```powershell
dotnet ef database update --project src/ApexPost.Infrastructure --startup-project src/ApexPost.Web
```

The same change as a script is in `database/schema/ApexPostDb-idempotent.sql`.

### New and changed endpoints

All of them are in [ApexPost.Api.http](ApexPost.Api.http) (section "Week 10"):

* `POST /api/intakes`: saves a counter intake. Needs the `Idempotency-Key` header (400 without it); the same key returns the first answer again with `Idempotent-Replay: true`. Optional `X-Device-Id`.
* `POST` and `PATCH` with an `Idempotency-Key` header on any other endpoint are also replayed by the idempotency middleware.
* `GET /api/v{n}/shipments/{trackingNumber}` returns an `ETag`; `PATCH .../status` accepts `If-Match` and answers `409` with the current version and status when it does not match, and returns the new `ETag` on success.

### Firebase setup (push messages, Android)

`google-services.json` belongs to your own Firebase project and is **never committed** (it is git-ignored). Without it the app still builds and runs; only push messages are unavailable.

1. In the [Firebase Console](https://console.firebase.google.com) create a project and add an **Android** app with the package name `com.apexpost.branch`.
2. Download `google-services.json` and put it in `src/ApexPost.Branch/Platforms/Android/`. The project file adds it as `GoogleServicesJson` when the file exists. [google-services.sample.json](src/ApexPost.Branch/Platforms/Android/google-services.sample.json) shows the shape with placeholder values.
3. Build and install the Android app, open **Settings**, turn **Push alerts** on and allow notifications (Android 13 and later ask at this moment). Choose your branch to subscribe to `branch-<city>`.
4. In the Console open Messaging, create a notification, and add the custom data key `trackingNumber` with an existing tracking number. Send it to the app, or to the topic `branch-<city>`. With the app open it appears as a banner; in the background or closed it appears in the notification shade, and a tap opens that shipment.

Firebase has no Windows support: the Windows build hides the alert settings and says so. Offline storage, the Notifications page and the app's own alerts work on Windows.

### Running the Android app on a phone

Connect the phone by USB with USB debugging on, start the API on `http://localhost:54403`, and forward the port so the phone's `localhost` is the PC:

```powershell
adb reverse tcp:54403 tcp:54403
```

A physical phone then uses `http://localhost:54403/`; the emulator keeps using `http://10.0.2.2:54403/`. Plain HTTP is allowed only for those two hosts (development only).

### Running the Branch app offline

* Browse shipments once while connected, then switch on airplane mode and restart the app: the lists, details and branch finder still open from the phone (with a "Last updated" line).
* Creating a shipment, changing a status and saving an intake while offline adds entries to the outbox. The shipment list shows **Waiting to send (n)** with a **Send now** button; the full list is under Settings, **Waiting to send**.
* When the connection is back the entries are sent oldest first. Each sent change, failure (400), conflict (409) and connection change also appears on the Notifications page.

### Courier app

`src/ApexPost.Courier` is the .NET MAUI version of the old courier app (Today's deliveries, Mark as delivered, Share summary; six deliveries from an embedded file, no sign-in). The old Xamarin.Forms source is kept in `legacy/` only as the starting point for the migration.

```powershell
dotnet build src/ApexPost.Courier -f net10.0-android
dotnet run --project src/ApexPost.Courier -f net10.0-windows10.0.19041.0
```

### Tests

```powershell
dotnet test tests/ApexPost.IntegrationTests
dotnet test tests/ApexPost.Branch.Tests
```

The integration tests include the intake, idempotency and conflict cases; the Branch tests cover the outbox processor, retry rules, cache masking and token storage.

