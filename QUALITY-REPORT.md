# Quality report (Week 6, A1)

Status of the evidence in this file:

* **Measured here** with the SonarSource C# analyzer rules (`SonarAnalyzer.CSharp`, the same rules SonarQube runs) and the .NET
  analyzer CA1502 (cyclomatic complexity). Numbers below marked "measured" come from real runs on this repository.
* **To be captured on the SonarQube server** (needs Docker, see [docs/week6/SONARQUBE-SETUP.md](docs/week6/SONARQUBE-SETUP.md)):
  coverage, duplications, technical debt, security hotspots, quality gate status. These cells say `TODO (server)`; do not
  submit them empty. Take the "before" screenshots from `master` before merging `week6/sonar-fixes`.

## 1. Baseline (before any fix)

Scope: production projects (Api, Application, Domain, Infrastructure, Web, Courier.Offline, Courier.Console, Courier.Domain);
generated code (`ApexPost.Client.cs`, EF migrations) excluded.

| Metric | Value | Source |
|--------|-------|--------|
| Analyzer findings (Sonar rules `S****`) | **104** | measured (SonarAnalyzer.CSharp) |
| Most frequent rules | S927 (22), S8949 (20), S6964 (10), S3358 (6), S6667 (5) | measured |
| Cognitive-complexity findings (S3776, default threshold 15) | 0 | measured |
| Highest cyclomatic complexity | `CounterSaleRequestValidator.IsValidRequest` = **28** (then `CompleteAsync` 47 as a whole method, see "Not fixed") | measured (CA1502) |
| Quality gate result | TODO (server) | SonarQube |
| Bugs / Vulnerabilities / Security hotspots / Code smells | TODO (server) | SonarQube |
| Coverage / Duplications | TODO (server) | SonarQube (coverlet, OpenCover) |
| Technical debt / debt ratio | TODO (server) | SonarQube |

Coverage input: the Week 5 suite via `coverlet.collector`, converted to OpenCover by `scripts/sonar-scan.ps1`.

## 2. Quality gate

`ApexPost Gate` (conditions on **new code**, because gating legacy code blocks every pull request):

| Condition | Why |
|-----------|-----|
| Coverage on new code >= 70 % | Week 5 established the suite; new code must come with tests. 70 % is reachable without testing trivial wiring. |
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

## 4. Suppressed rules

None. No `#pragma warning disable`, `[SuppressMessage]` or `.editorconfig` severity downgrade was added.

## 5. Not fixed (and why)

* `CounterSaleService.CompleteAsync` (cyclomatic 47) is the next refactoring candidate; it is the main transaction workflow
  and is covered by SQL integration tests, so it deserves its own change rather than being rushed into this one.
* S927 (22), S8949 (20): naming / parameter-name rules on public interfaces and records; changing them renames public API
  members used by generated clients, so they are left for a deliberate API-versioning step.
* Critical/Blocker issues: the local analyzer output does not carry SonarQube severities, so this is unknown until the server scan runs. If it reports any,
  fix them or record a justified false positive here.

## 6. Screenshots (docs/week6/)

`sonar-before-dashboard.png`, `sonar-quality-gate-definition.png`, `sonar-before-issues.png`, `sonar-after-dashboard.png`,
`sonar-after-gate-passed.png`.
