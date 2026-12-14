# AI usage declaration (Week 6)

## Tools used
- **Claude Code** (Anthropic's AI coding assistant, run in the Claude desktop app) during Week 6.
- **GitHub Copilot** during Week 5 (see `COPILOT-LOG.md` and `SUBMISSION-NOTE.md`).

## What Claude Code was used for in Week 6
- Writing and refactoring code: the Blazor admin panel, logging and telemetry setup,
  the security fixes found by SonarQube and the other scans, and the CompleteAsync refactor.
- Writing unit and integration tests, including tests for each security fix.
- Drafting the documents (QUALITY-REPORT.md, SECURITY-FINDINGS.md, DEBUGGING-LOG.md,
  OBSERVABILITY.md, MOBILE-SECURITY.md, ADMIN-PANEL.md) and the README run instructions.
- Running the SonarQube scan and preparing evidence screenshots (some tables and console
  outputs were rendered from real tool output; they are labelled as such in the documents).

## What I did myself
- Chose the approach and the scope, and reviewed and ran the code and tests.
- Took the Visual Studio debugger screenshots (conditional breakpoint, tracepoint, Diagnostic Tools) and the Admin login screenshot of the new e-mail and password form (`docs/week6/admin/admin-login.png`).
- Took the Burp Suite screenshots `docs/week6/burp/burp-12-tampered-exp.png`, `docs/week6/burp/burp-13-decoder.png`, `docs/week6/burp/burp-14-web-cookie-flags.png` and
  `docs/week6/burp/burp-16-web-injection.png`, and the login re-tests `burp-17-login-401.png` (wrong password gives the same generic 401) and `burp-18-login-429.png` (rate limit gives 429) myself: I edited the token in Decoder and sent it from Repeater, loaded the demo data into my
  local database, logged in to the counter web app through Burp's browser, and checked that a `<script>` payload comes back
  HTML-encoded. For the login re-tests I sent the requests from Repeater and triggered the rate limit. Claude Code gave me the steps and checked the screenshots for visible secrets.
- Ran the tools on my own machine. Claude Code started the SonarQube container and scans, produced the Sonar and console-output
  images, and sent the requests for `burp-01` to `burp-11` through the proxy; I supplied the machine and reviewed the results.

## Checking
I read and ran the generated code and can explain it. Every claim in the
reports comes from a real run on my machine; where something could not be
done (for example the Burp "before fix" capture) the report says so.