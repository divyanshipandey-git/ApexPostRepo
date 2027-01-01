# AI usage declaration (Week 6)

## Tools used
- **Claude Code** (Anthropic's AI coding assistant, run in the Claude desktop app) during Week 6.
- **GitHub Copilot** during Week 5 (see `COPILOT-LOG.md` and `SUBMISSION-NOTE.md`) and, as the commit trailers below show, in Week 3.

## What Claude Code was used for in Week 6
- Writing and refactoring code: the Blazor admin panel, logging and telemetry setup,
  the security fixes found by SonarQube and the other scans, and the CompleteAsync refactor.
- Writing unit and integration tests, including tests for each security fix.
- Drafting the documents (QUALITY-REPORT.md, SECURITY-FINDINGS.md, DEBUGGING-LOG.md,
  OBSERVABILITY.md, MOBILE-SECURITY.md, ADMIN-PANEL.md) and the README run instructions.
- Running the SonarQube scan and preparing evidence screenshots (some tables and console
  outputs were rendered from real tool output; they are labelled as such in the documents).
- Final improvement round (14 December 2026), all done by Claude Code and then run and checked: refactoring the last
  high-complexity code (`TransactionsController.Create`, the Offline console tool, the DemoSeed tool, the API `Program.cs`) with
  tests; the account lockout for administrator sign-in (`LoginLockout`) with tests; the tracking-number search box in the admin
  panel; the IDOR "before the fix" evidence (the code from just before the fix was built in a temp folder and run on localhost
  beside the fixed code, requests sent with curl); the dump of the running API and the reading of all its thread stacks
  (`dotnet-dump`); the removal of the `Server` header and the masking of the recipient phone in courier list responses (F-12
  mitigation, `ContactMasking`) with tests; and the matching updates to the reports. These were AI-written, not done by me by hand.

## What I did myself
- Chose the approach and the scope, and reviewed and ran the code and tests.
- Took the Visual Studio debugger screenshots (conditional breakpoint, tracepoint, Diagnostic Tools) and the Admin login screenshot of the new e-mail and password form (`docs/week6/admin/admin-login.png`).
- Took the Burp Suite screenshots `docs/week6/burp/burp-12-tampered-exp.png`, `docs/week6/burp/burp-13-decoder.png`, `docs/week6/burp/burp-14-web-cookie-flags.png` and
  `docs/week6/burp/burp-16-web-injection.png`, and the login re-tests `burp-17-login-401.png` (wrong password gives the same generic 401) and `burp-18-login-429.png` (rate limit gives 429) and `burp-19-idor-before-courier2-sees-foreign-scans.png` (the IDOR "before the fix" request in Repeater, with the pre-fix API started on localhost by Claude Code, who also gave me the steps) and `burp-20-delete-courier-403.png` (a Courier token on DELETE gets 403, sent and captured by me) myself: I edited the token in Decoder and sent it from Repeater, loaded the demo data into my
  local database, logged in to the counter web app through Burp's browser, and checked that a `<script>` payload comes back
  HTML-encoded. For the login re-tests I sent the requests from Repeater and triggered the rate limit. Claude Code gave me the steps and checked the screenshots for visible secrets.
- Ran the tools on my own machine. Claude Code started the SonarQube container and scans, produced the Sonar and console-output
  images, and sent the requests for `burp-01` to `burp-11` through the proxy; I supplied the machine and reviewed the results.

## Earlier weeks: commits that credit Copilot as co-author
Seven commits from 1 to 3 November 2026 (the Week 3 SQL Server work) end with the line
`Co-authored-by: Copilot <223556219+Copilot@users.noreply.github.com>`. The trailer is part of the commit message, so it is public.

| Commit | Date | Subject | Size |
|---|---|---|---|
| `fcc2c71` | 2026-11-01 | Complete Week 3 SQL Server implementation | 78 files, +16330 / -216 |
| `34cda78` | 2026-11-02 | Complete Week 3 SQL persistence and submission documentation | 26 files, +1745 / -45 |
| `fc4d65d` | 2026-11-02 | Complete Week 3 SQL gap remediation | 77 files, +3214 / -153 |
| `eb7dd2c` | 2026-11-03 | Complete Week 3 SQL remediation and trainer verification | 75 files, +2812 / -271 |
| `125c1db` | 2026-11-03 | Merge feature/week3-sql-gap-remediation (merge commit) | 117 files, +5901 / -299 |
| `9e93aef` | 2026-11-03 | Close targeted Week 3 audit gaps | 33 files, +610 / -108 |
| `9818656` | 2026-11-03 | Clarify persisted audit boundary | 3 files, +29 / -13 |

What these commits contain (from `git show --stat`): EF Core migrations and SQL repositories, SQL scripts and report queries
(`sql/`, `database/queries/`), report views and controllers, architecture decision records and other documents (`docs/`, `docs/adr/`),
and tests. What the repository cannot show: which lines or files Copilot suggested, because no prompt log or per-file marker was kept for
Week 3 (the Week 5 drafts, by contrast, are marked `AI-ASSISTED` and logged in `COPILOT-LOG.md`). For that reason this declaration gives the
scope of the commits, not a claim about how much of each was written by the tool. This is the full list of commits with this trailer
(`git log --grep="Co-authored-by: Copilot"`).

## Commit authorship

79 commits from 3 to 16 November 2026 (Weeks 3 and 4) show the author `User <user@example.com>`. They are my own work, made on my
machine before I had set my git name and e-mail, so git used its default identity. Nothing was rewritten: the history and the
commit hashes are unchanged, and a `.mailmap` file in the repository root maps that identity to my name, so `git log` and
`git shortlog` show all commits under my name (GitHub's web page does not read `.mailmap` and still shows "User" for them).
Where an AI tool helped in those weeks (GitHub Copilot) it is disclosed above, including the commits with a co-author trailer.

## Weeks 7 and 8: ApexPost Branch App (.NET MAUI)

Claude Code (Anthropic) wrote the app (`src/ApexPost.Branch`), `MAUI-DESIGN.md` and the README section, and installed the MAUI workloads and the Open Sans fonts (SIL OFL licence kept next to them) after I approved each step. It built both targets and started the Windows app to check that it opens. I signed in with the demo account and took most of the Windows screenshots in `docs/week7-8/` myself. Claude Code captured two Windows screens (the shipment details tabs, to avoid the "Activate Windows" watermark), all the Android screens and the 404 and 429 error screens, by driving the emulator with adb after I had signed in; I clicked through the Windows light-theme screens and Claude Code captured each window on my say-so, and it found and fixed two Android layout bugs on the way (overlapping City/Postal code/Country fields on the edit form, and the dark "Sign out" text in the flyout). I checked every screenshot for visible secrets and report anything that does not work. The work is on one branch, `week7-8-maui`, merged by a pull request.

## Week 9: Branch Operations Toolkit

**Tool:** Claude Code (Anthropic), used as a coding assistant. The app work was on the branch `week9-branch-ops`; later documentation, test and decision-file changes went through four small pull requests (50 to 53).

**Code and tests:** Claude Code wrote the Week 9 features in `src/ApexPost.Branch` (Toolkit migration, Shell routes, scanner, intake, dispatch bag, label, CSV import, nearest branch, day report, themes), the sample CSV, and the unit tests in `tests/ApexPost.Branch.Tests`. It built both targets, ran the app on the Android emulator and the Windows app, and found and fixed bugs this way (pages not loading on appearing, `branches.json` not packaged, a label left in view being rejected again and again in bag mode).

**Evidence:** Claude Code took the emulator and Windows screenshots in `docs/week9/`, made the screen recording `docs/week9/demo.mp4` from the Windows app, and ran the emulator measurements in `DECISIONS.md` (scan times, photo sizes, GPS fix times, the CSV import result). Those numbers come from the Android emulator and simulated positions, not from a physical phone. The test code `1234` and the generated labels were used instead of the trainer's personal code.

**`DECISIONS.md`:** the choices in it are mine (library, photo size, GPS accuracy, when to ask for permissions, CSV rules, bag limit, Windows fallback). Claude Code listed which facts each decision still needed, put the sections together into one file, restored the screenshot lines and tables, and fixed the layout and a few numbers and table headings so they match the measurements. The wording of the decisions is mine, edited by me, and I am responsible for it. The handwritten summary photo was dropped by the trainer.

**What I did:** set the scope and the rules for the week (one branch for the app, small commits, no secrets, nothing internal committed), decided what to keep, approved every push and merge, and reviewed the changes before they were pushed.

## Week 10: Offline counter, push alerts and legacy migration

**Tool:** Claude Code (Anthropic), used as a coding assistant. The trainer said the "no AI" declaration does not apply this week.

**Code:** Claude Code wrote the API additions (intake endpoint, idempotency middleware, row version and ETag checks, migration), the Branch app's Couchbase layer, outbox, notifications, Firebase code and settings, the secure token storage, the Courier app (legacy copy, Upgrade Assistant run, manual single-project version), and the tests for them. It ran the builds and tests.

**Documents:** Claude Code wrote `WEEK10-DESIGN.md`, `MIGRATION-ASSESSMENT.md` and the Week 10 parts of the README. The legacy Courier source in `legacy/` was written for this exercise from the description in the brief; it was not built, and the Upgrade Assistant was run on a copy of it.

**`DECISIONS-W10.md`:** my own writing. Claude Code explained what each decision should cover and which measurements were needed; it did not write or edit the file.

**What I did:** set the rules for the week (two branches, small commits, no secrets or personal data in the repository), created the Firebase project, ran the app on the phone, took the screenshots and measurements, and approved every push and merge.

## Checking
I read and ran the generated code and can explain it. Every claim in the
reports comes from a real run on my machine; where something could not be
done or was done differently (for example MFA and password
reset are not built; Azure is not used) the report says so.
