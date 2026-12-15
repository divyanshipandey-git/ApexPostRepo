# Quality report (Week 6, A1)

Status of the evidence in this file:

* **Measured here** with the SonarSource C# analyzer rules (`SonarAnalyzer.CSharp`, the same rules SonarQube runs) and the .NET
  analyzer CA1502 (cyclomatic complexity). Numbers below marked "measured" come from real runs on this repository.
* **Measured on a SonarQube Community server** (`sonarqube:community` 26.11 in Docker, project key `ApexPost`, coverage from the Week 5 suite). See section 7 for the before/after numbers.

## 1. Baseline (before any fix)

Scope: production projects (Api, Application, Domain, Infrastructure, Web, Courier.Offline, Courier.Console, Courier.Domain);
generated code (`ApexPost.Client.cs`, EF migrations) excluded.

| Metric | Value | Source |
|--------|-------|--------|
| Analyzer findings (Sonar rules `S****`) | **104** | measured (SonarAnalyzer.CSharp) |
| Most frequent rules | S927 (22), S8949 (20), S6964 (10), S3358 (6), S6667 (5) | measured |
| Cognitive-complexity findings (S3776, threshold 15) | **0 under the default profile** (rule S3776 is not active there, so nothing was measured); **10 after enabling S3776** in the `ApexPost way` profile (section 13) | measured |
| Highest cyclomatic complexity | `CounterSaleRequestValidator.IsValidRequest` = **28** (then `CompleteAsync` 47 as a whole method, see "Not fixed") | measured (CA1502) |
| Technical debt / debt ratio | 75 min (default profile) or 135 min (with S3776 on) / **0.0 %** (135 min against 562,590 min of development cost = 0.024 %, rating A) | SonarQube server (section 11, section 13) |
| Server baseline | see section 7 | SonarQube |

Coverage input: the Week 5 suite via `coverlet.collector`, converted to OpenCover by `scripts/sonar-scan.ps1`.

The script runs the test projects one after another. In the final scan rounds the unit-test project once waited forever for a key press when started from a real console window (found with `dotnet-dump`; the cause, `ConsoleMenu.WaitForKey`, is fixed with an injectable `PressAnyKey`). The sequential loop in the script was added afterwards as a second safeguard and has the same effect on the coverage files; the final numbers in this report come from a scan run that way.

## 2. Quality gate

`ApexPost Gate` (conditions on **new code**, because gating legacy code blocks every pull request):

| Condition | Why |
|-----------|-----|
| Coverage on new code >= 80 % | Week 5 established the suite; new code must come with tests. 80 % is the Sonar way default; it was first set to 70 % and raised to 80 % on 2026-12-14. |
| No new Blocker or Critical issues | Those are the issues that cause defects or vulnerabilities. |
| Security hotspots reviewed = 100 % | A hotspot is "needs a human decision"; unreviewed means undecided. |
| Duplicated lines on new code <= 3 % | Copy-paste is where fixes get missed. |
| Reliability, Security, Maintainability rating on new code = A | Standard "clean as you code" gate. |

## 3. Fixes made

| # | Rule / finding | Where | Fix | Proof |
|---|----------------|-------|-----|-------|
| 1 | **High complexity** (cyclomatic 28; one boolean expression with ~30 conditions) | `CounterSaleService.IsValidRequest` | Moved to `CounterSaleRequestValidator`, split into `AreProductsValid`, `IsProductLineValid`, `IsShippingValid`, `IsMoneyOrderValid`, `IsIdentityValid`, `HasBoundedText` and named limit constants. Every method is now <= 8 (CA1502 no longer reports it). | 46 characterization tests were written against the original expression first and pass unchanged after the split; all 253 unit tests green. |
| 2 | S125 commented-out code | `SqlRepositories.cs` (old `usp_DailyBranchSales` call) | Deleted the dead block (it stays in git history). | Build and Infrastructure tests green. |
| 3 | S1905 redundant cast | `ScanUploadService.cs` | Removed `(ScanType)` cast on a value that already has that type. | Api tests green. |
| 4 | S1481 unused local | `SyncService.cs` (`previousStatus`) | Removed. | Build, Courier tests green. |
| 5 | S3358 nested ternary | `ReportsController.cs` | Extracted `requestedBranch`; one ternary per expression. | Web integration tests green. |

Before/after (measured): analyzer findings **104 -> 100**. S125 1 -> 0, S1905 1 -> 0, S1481 3 -> 2, S3358 6 -> 5.
Cyclomatic complexity of the refactored method **28 -> 8 or less** per method.

Verification: `dotnet test ApexPost.sln` after the changes: Domain 330, Api 39, Courier.Offline 53, Unit 253, Integration 39,
Application 168 (22 skipped), Specs 71, Web integration 76 (5 skipped); 0 failures. The skips are existing and unchanged.
(These counts are from the time of this section. The current counts are in sections 12 and 13 and in README.md, "Last full run".)

## 4. Suppressed rules

None. No `#pragma warning disable`, `[SuppressMessage]` or `.editorconfig` severity downgrade was added.

## 5. Not fixed (and why)

* `CounterSaleService.CompleteAsync` (cyclomatic 47) is the next refactoring candidate; it is the main transaction workflow
  and is covered by SQL integration tests, so it deserves its own change rather than being rushed into this one.
* S927 (22): parameter-name rule on public interfaces and records; changing them renames public API members used by generated clients, so they are left for a deliberate API-versioning step.
* S6964 (10, "under-posting"): value-type properties on input models should be nullable or `[Required]`. Changing the view models changes validation behaviour of Razor forms, so it needs its own change with form tests.
* S6966: fixed for the three `app.Run()` calls and the sync semaphore wait (commit on `week6/sonar-reliability`); one `MemoryStream.Write` in `JsonDataImporter` remains (in-memory stream, no real I/O). These were not re-scanned after the fix, so the server counts in section 7 do not include it.
* S9379 (`autofocus` on the login e-mail field, accessibility): left as is, the focus on the first field is intended.
* `CounterSaleService.CompleteAsync` was refactored in section 10.
* Coverage of new code is **16.7 %** against the 80 % gate (section 7). Most of the Week 6 additions (Admin pages, console menu, Observability wiring) have unit tests only for their logic, not for the rendered pages. The gate is therefore reported as **Failed** and not hidden.

## 6. Server-side findings fixed

The first server scan reported things the local analyzer run had not grouped as bugs or vulnerabilities:

| Rule | Count | Fix |
|---|---|---|
| S6444 (vulnerability): regular expression without timeout (`TrackedShipment`, `LocalScanDocument`) | 2 | match timeout of 100 ms; the courier model also anchors with `\z` |
| S8949 (bug): cancellation token not passed to an awaited call | 22 | token passed in `ConsoleMenu`, `SyncService`, `SameBranchRequirement`, admin login; Ctrl+C now exits the menu loop cleanly |
| S3903 (bug): types in the global namespace (`tools/ApexPost.Client.Consumer`) | 3 | moved into `ApexPost.Client.Consumer` |
| S2930 (bug): `CancellationTokenSource` not disposed | 1 | disposed when the menu loop ends |

Fix commits: `7fb3028` and `cb8e169` on `week6/sonar-server-fixes`.

## 7. Server results (SonarQube, three analyses of the same project)

| Metric | Baseline (before Week 6 refactors, commit `160cc1b`) | After fixes (this branch) |
|---|---|---|
| Lines of code | 18,753 | 19,952 (Admin panel and observability added since) |
| Bugs | 24 (reliability E) | **0** |
| Vulnerabilities | 2 (security B) | **0** (security A) |
| Security hotspots | 0 | 0 |
| Code smells | 101 | 114 (new code adds some; section 5) |
| Maintainability rating | A | A |
| Coverage | 56.2 % | 54.8 % |
| Duplications | 1.9 % | 1.7 % |
| Quality gate | OK (first analysis, nothing to compare to) | **Failed**: coverage on new code 16.7 % < 80 % |

Notes for honesty:

* The new SonarQube model also shows 16 "reliability impact" smells (S6964, S6966, S9379) and a reliability rating of C on the Overall Code tab; the legacy bug count is 0. These are listed in section 5.
* Technical debt was not recorded at the baseline in this document; the server keeps it per analysis, see the history table in section 11 (technical debt 75 min at the baseline analysis, 45 min now; debt ratio 0.0 % throughout).
* The gate failed on new-code coverage and I did not lower the threshold or exclude files to make it pass.
* Raw counts above were read from the server API after each analysis.

## 8. Screenshots (docs/week6/)

`docs/week6/sonar/sonar-dashboard.png` (summary, gate Failed on new-code coverage), `docs/week6/sonar/sonar-overall-code.png` (overall ratings and coverage),
`docs/week6/sonar/sonar-activity-history.png` (the analyses over time). Before and after, final set (section 12): `sonar-before-dashboard.png`, `sonar-before-overall-code.png`, `sonar-after-dashboard.png`, `sonar-after-overall-code.png`, `sonar-quality-gate-definition.png`.

## 9. Follow-up scan after the coverage tests (2026-12-13)

The gate in section 7 failed on new-code coverage (16.7 % < 80 %). I added tests for the uncovered new lines: the courier console menu (`ConsoleMenuTests`, 16 scenarios driven by scripted input and a loopback HTTP listener), the admin login failure paths (`LoginEndpointTests`, which needed `LoginAsync` made `internal` plus `InternalsVisibleTo`), and tracking-number validation. No threshold was changed and no file was excluded.

| Measure | Result |
|---|---|
| Quality gate | **OK** (new-code coverage 88.1 % >= 80 %, new violations 0, new duplication 0.0 %) |
| Overall coverage | 59.5 % (was 54.8 %) |
| Bugs / vulnerabilities | 0 / 0 |
| Code smells | 110 (was 114) |

Read the 88.1 % correctly: SonarQube's new-code period here is "previous version", i.e. what changed since the last scan (the S6966 fix and these tests), not the whole of Week 6. Overall coverage of the project is still 59.5 %. `CompleteAsync` was refactored afterwards, see section 10.

## 10. `CompleteAsync` refactor and the smells that remained (2026-12-13)

* **Refactor.** `CounterSaleService.CompleteAsync` (cyclomatic complexity 47) is now a short sequence of private steps: `ResolveCallerAsync`, `ResolveProductsAsync`, `PriceShipping`, `PrepareMoneyOrder`, `BuildTransaction`, `ReserveStockAsync`, the transaction, `CompensateFailedSaleAsync`, `SendPostSaleNotificationsAsync`. Behaviour is unchanged. Before touching it I wrote 27 characterization tests (`CounterSaleServiceCharacterizationTests`, mocks only, so they always run, unlike the SQL Server suite which is skipped here) and ran them against the old code first. They cover every status the method can return, stock restore, staged shipment and money-order clean-up, cancellation and the high-value and low-stock notifications. The file's total complexity is now 87 across all methods (the `CompleteAsync` method itself is small); the per-method figure was not read from the server.
* **Smells fixed.** `UpdateStatusRequest.Status` is now `required` (a body without `status` used to bind silently to the first enum value; now 400). `StaffManagementViewModel.Role` is nullable with `[Required]`, so a missing role is a validation error instead of defaulting to `CounterClerk`. `autofocus` was removed from the login e-mail field (S9379).
* **Smells left.** 9 reliability-impact smells remain, all S6964 on view-model properties that are only ever output (`Fee`, `Total`, `Quantity`, boolean flags whose default is the right value). Making them nullable would add no safety and would change Razor bindings, so I left them and say so here.
* **Gate.** After these changes the gate is OK again: new-code coverage 83.5 %, new violations 0, new duplication 0.0 %. Overall coverage 60.2 %, bugs 0, vulnerabilities 0, code smells 107. The first two scans after the refactor failed the gate (coverage 76.3 %, then one new `CA1859` warning), and I fixed both by adding tests and a parameter type, not by changing the gate. As in section 9, "new code" means changes since the previous scan.

## 11. Technical debt, history and gate definition (2026-12-13)

* `docs/week6/sonar/sonar-baseline-vs-now-history.png` is a table built from the server's own measure history
  (`/api/measures/search_history`): the first row is the baseline analysis (24 bugs, 2 vulnerabilities, 101 smells,
  coverage 56.2 %, technical debt 75 min), the last row is the latest analysis. It replaces the baseline dashboard
  screenshot that was not taken at the time; it is a rendering of the server data, not a screenshot of the Sonar UI.
* Technical debt (sqale index): 75 min at the baseline, 80 min after the first fixes (the analyzer found more smells in
  the new tests and code), 45 min now. Debt ratio is 0.0 % in every analysis, rating A.
* The gate used in the early analyses was the built-in "Sonar way". The `ApexPost Gate` described in section 2 was
  created on the server afterwards (new coverage < 80 %, new Blocker/High issues, hotspots reviewed < 100 %,
  new duplication > 3 %, reliability/security/maintainability rating worse than A on new code) and assigned to the
  project; later analyses are evaluated against it. The section 9 figures (new-code coverage 83.5 %) were measured
  against the built-in gate, whose coverage threshold is 80 %.

The latest analysis (run after the Web app got Serilog and tracing) was evaluated against `ApexPost Gate` and **passed**:
new-code coverage 88.4 % (required >= 70 % at that time), 0 new issues. Overall: 0 bugs, 0 vulnerabilities, 107 smells,
coverage 60.5 %, technical debt 45 min. Screenshots: `docs/week6/sonar/sonar-quality-gate-definition.png` (the gate
conditions) and `docs/week6/sonar/sonar-dashboard-gate-ok.png` (Passed under that gate).

## 12. Final before and after (2026-12-14)

The baseline dashboard was not screenshotted in the first analysis. To get a real "before" picture the original commit `160cc1b` was analysed again from a clean copy (no git history) as a **separate SonarQube project, `ApexPost-Baseline`**, with the same scanner and rules. It reproduced the recorded baseline exactly. The "after" is the current code, analysed with the SQL Server integration tests enabled (`APEXPOST_SQL_TEST_CONNECTION`), so all 27 tests that are skipped without a database run.

| Metric | Before (commit `160cc1b`) | After (current code) |
|---|---|---|
| Bugs | 24 | **0** |
| Vulnerabilities | 2 (security B) | **0** (security A) |
| Security hotspots | 0 | 0 |
| Code smells | 101 | 83 |
| Technical debt | 75 min | 20 min |
| Coverage (overall) | 56.2 % | 71.7 % |
| Duplications | 1.9 % | 1.7 % |
| Quality gate | first analysis, no new code to judge | **Passed** under `ApexPost Gate` (new-code coverage 82.1 %, required >= 80 %) |

What changed since the previous section: the smells fixed in the Counter web app, domain and notification code (model binding on output-only properties, argument guards, switch defaults, `GC.SuppressFinalize` in test `Dispose`, generic `Enum.IsDefined`), and tests for the new Admin dashboard chart components (`ChartComponentTests`), which lifted new-code coverage from 65.0 % to 82.1 %.

Still open, and not hidden: the Overall Code tab shows reliability **C** (4 issues, all S6964 on checkbox properties, where `[BindRequired]` broke six form tests so it was reverted), and 79 maintainability issues (before the last one-line fix of an unawaited stream write), almost all Info-level analyzer notes (CA1873, CA1859). Overall coverage is 71.7 %, below the 80 % the gate requires only of **new** code. The "before" project is a re-analysis, not a screenshot taken in the past, and the dashboard for it is labelled `ApexPost-Baseline`.

## 13. Cognitive complexity (rule S3776) and the final gate (2026-12-14)

Section 1 reports 0 findings for rule S3776 under the default profile because that rule is **not active** in SonarQube's built-in C# profile, so
the refactor in section 3 (a cyclomatic-28 method) was never measured as cognitive complexity. To measure it, a copy of the default
profile named **`ApexPost way`** was created with S3776 activated (threshold 15, severity Critical) and assigned to both
projects. Both the original commit (`ApexPost-Baseline`) and the current code were analysed again with it.

| | Before (commit `160cc1b`) | After |
|---|---|---|
| Methods or files over cognitive complexity 15 | **10** | **0** |
| `CounterSaleService.cs` (file-level finding) | **75** | below 15 (`PersistSaleAsync` extracted) |
| `SyncService.SyncPendingScansAsync` | **50** | below 15 (split into `CheckSyncAllowed`, `BuildBatches`, `UploadAllAsync`, `UploadBatchAsync`, `ApplyResponseAsync`, `CompleteSync`) |
| `TrackedShipment.UpdateDetails` | 16 | below 15 (`KeepOrTrim`, `ValidatedWeight`, `ValidatedDeclaredValue`) |
| `Web/DependencyInjection.AddCounterSaleConfiguration` | 22 | below 15 (`ReadDecimal`, `ReadPricingRule`, `ReadWeightLimits`) |
| `DemoDataProvisioner.ProvisionAsync` | 17 | below 15 (`ValidateArguments`) |
| `TransactionsController.Create` | 46 | below 15 (`BuildProductLines`, `BuildMoneyOrder`, `BuildVerification`, `BuildShipping` and small validity checks; the Web tests, including 10 new ones for the form rules, are green) |
| `tools/ApexPost.Courier.Offline.Console/Program.cs` | 43 | below 15 (menu moved into `ConsoleHarness`, one small method per menu option) |
| `tools/ApexPost.DemoSeed/Program.cs` | 35 and 30 | below 15 (command line moved into `DemoSeedCli`, one method per command, account provisioning split into `EnsureAccountAsync` and helpers) |
| `Api/Program.cs` (top-level) | 24 | below 15 (JWT events moved to `JwtBearerProblemDetailsEvents`, security headers to `SecurityHeadersExtensions`, Swagger UI set-up to `SwaggerUiExtensions`; 4 new integration tests, `SecurityHeadersAndSwaggerTests`) |
| Reliability issues (S6964, S6966) | 39 (reliability E, 24 bugs) | **0** |

The refactors keep behaviour: every test suite is green (Domain 330, Offline 60, Api 63, Unit 283, Integration 51, Application
217, Specs 71, Admin 36, Observability 15, Web 92; 0 skipped with the SQL tests enabled). `SensitiveDataEnricher.Clean` and `AdminApi.ParseProblem` were also split into helpers
(Sonar did not list them among the 10 at the baseline).

Screenshots: `docs/week6/sonar/sonar-s3776-before.png` and `sonar-s3776-after.png` (the S3776 issue lists), `sonar-after-dashboard.png`.

**Still open:** none. The last scan (2026-12-14, after the final round) lists **0** open S3776 findings; the four that were left (the Offline console tool, the DemoSeed tool, `TransactionsController.Create`) were refactored, with the existing tests green.

**Gate:** `ApexPost Gate` is **OK**: new-code coverage **84.2 %** (limit 80 %) on 768 new lines to cover, 0 Blocker, 0 High, 0.0 % duplication on new code, reliability, security and maintainability ratings A (screenshot `sonar-dashboard-gate-ok.png`). History: the first run with the S3776 rule on failed (one new High issue in `SyncService`, which an earlier Week 6 fix had touched, so it counted as new code); it was refactored rather than the rule or the gate being relaxed. Two later refactors each briefly failed the coverage condition (78.6 % after the API `Program.cs` split, 78.5 % after the final round, because new code such as the sign-in lockout and the form-validation helpers had untested branches). Each time tests were added (4 for Swagger and the security headers; 10 for the lockout clean-up and the counter-sale form rules) and the gate returned to OK. The condition was never lowered.

| Final numbers (current code, rule on) | |
|---|---|
| Bugs / vulnerabilities / hotspots | 0 / 0 / 0 |
| Code smells | 81 |
| Technical debt | 0 min (as reported by the server) |
| Debt ratio | **0.0 %** (baseline 0.024 %), maintainability rating A |
| Coverage (overall, SQL tests enabled) | 73.0 % |
| Baseline, same rules | 24 bugs, 2 vulnerabilities, 111 smells (the extra 10 are S3776), 135 min debt, 56.2 % coverage |
