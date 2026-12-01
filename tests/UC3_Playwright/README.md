# SaigonBite UC3 — Playwright browser suite

## Setup (Windows PowerShell 5.1)
Requires the existing UC3 backend patch, UI Upgrade patch, .NET SDK targeting net10.0, Node.js 20+ (prefer a supported LTS), local SQL Server Express and the seeded SaigonBiteUC3Dev database. No production credentials or production database. The first run needs internet for npm and Chromium. Stop any running SaigonBite application from this project before starting (Ctrl+C or Shift+F5); leave SQL Server running. Copy this folder to `<project>\tests\UC3_Playwright` (not into the MVC project's wwwroot).

```powershell
cd D:\Coding\SaigonBite-UC3\Team7_SE_SaigonBite-main
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\UC3_Playwright\Run-UC3E2E.ps1 -ServerInstance '.\SQLEXPRESS'
```

Append `-Headed` to observe Chromium. The runner checks demo accounts, builds the solution, installs the pinned Playwright package and Chromium, starts its own app on http://localhost:5114, runs 12 tests (one worker, zero retries), and Playwright stops its own app at the end. It will not reuse a server already on port 5114. Default demo password is `UC3Demo!2026`; override only for local demo accounts using `$env:UC3_E2E_PASSWORD` if changed. Do not use this script against a shared database. It needs permission to execute the existing stored procedures.

Each workflow creates uniquely tagged demo orders via the existing `usp_PlaceOrder` and kitchen transitions. Tests use real browser forms for the main shipper and admin actions, authenticated API requests for negative tests and SQL reads for persisted assertions. Some fixtures are assigned by SQL to isolate individual tests. Payment MOMO is the project's simulated payment, not a live sandbox. Test orders and notes stay in SaigonBiteUC3Dev for evidence; no existing orders are reset, no database is dropped, no users are modified. The history pagination test only adds completed demo orders if fewer than seven exist for Shipper 1. A failed run can leave active fixture orders; repeated failures can affect hub load; inspect fixtures before rerunning, and use a separate test DB instance if necessary. Never manually force status backwards to reuse orders. Run one suite at a time. Do not change data manually while the suite is running.

## Results
The runner prints the exact artifact directory `tests\UC3_Playwright\artifacts\<run-id>`:
- `html-report/index.html` — interactive report (open via Playwright show-report below)
- `results.json` and `junit.xml` — machine-readable results
- `test-results/` — screenshots/video/traces on failures and test attachments
- `run.log` — PowerShell transcript (JSON is the authoritative result)

```powershell
cd .\tests\UC3_Playwright
$latest = Get-ChildItem .\artifacts -Directory | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if (Test-Path (Join-Path $latest.FullName 'html-report\index.html')) {
    & .\node_modules\.bin\playwright.cmd show-report (Join-Path $latest.FullName 'html-report') --host localhost
}
```

Only mark PASS after a real successful run. If there is a failed assertion, inspect the report rather than disabling security or weakening tests. HTTP 400 without token, HTTP 403 with wrong role, and 302 for guest login challenge are expected only in their negative tests. Business-rule refusals return an error alert after redirect, so tests also verify the SQL snapshot is unchanged. Responsive tests may reveal pre-existing layout issues (not yet proven). Results generated on the user's computer are not included in this source archive. The previous SQL assertion suite and full project EP/BVA pricing tests are separate; this suite does not certify the whole project or Tier 4 by itself.

Commit source files and generated package-lock.json after successful local installation. Do not commit node_modules, traces, raw session artifacts, videos or local credentials. Demo traces can contain login form values and cookies: keep them local, redact sensitive data in evidence shared externally. No application source files are overwritten.


## Final UC3 End-to-End Testing

### Environment

- ASP.NET Core / .NET 10
- Microsoft SQL Server Express
- Database: SaigonBiteUC3Dev
- Node.js 20 or newer
- Playwright 1.56.1
- Installed Google Chrome
- Test server: http://localhost:5114

### Running the test suite

Stop any running SaigonBite application before testing.

Run the following command from the project root:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\UC3_Playwright\Run-UC3E2E.ps1 -ServerInstance ".\SQLEXPRESS" -Headed
```

To run an individual test:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\tests\UC3_Playwright\Run-UC3E2E.ps1 -ServerInstance ".\SQLEXPRESS" -TestFilter "E2E-01" -Headed
```

Remove -Headed to run in headless mode.

The runner checks the database and test accounts,
builds the application, installs npm dependencies,
validates Google Chrome and executes the test suite.

### Final test results

Test date: December 1, 2026

| Metric | Result |
|---|---|
| Total test cases | 12 |
| Passed | 12 |
| Failed | 0 |
| Pass rate | 100% |
| Execution time | 37.7 seconds |

### Test coverage

| Test ID | Description | Result |
|---|---|---|
| E2E-01 | Authentication and login | PASS |
| E2E-02 | Guest access control | PASS |
| E2E-03 | Role authorization and HTTP 403 | PASS |
| E2E-04 | Shipper assignment and COD delivery | PASS |
| E2E-05 | Failed COD delivery | PASS |
| E2E-06 | Failed online delivery and payment review | PASS |
| E2E-07 | Delivery notes CRUD and finalization | PASS |
| E2E-08 | Ownership and CSRF protection | PASS |
| E2E-09 | Search, filtering, pagination and EN/VI | PASS |
| E2E-10 | Responsive layouts at 360px and 768px | PASS |
| E2E-11 | Successful online delivery | PASS |
| E2E-12 | Cancellation of confirmation dialogs | PASS |

### Browser compatibility adjustments

The test suite uses installed Google Chrome instead
of downloading bundled Chromium.

Responsive sidebar selectors and anti-forgery token
retrieval were updated to support the revised UI.

Video recording is disabled to avoid the FFmpeg
dependency. Screenshots, traces and structured test
reports remain available.

### Test evidence

Generated reports are stored in:

tests/UC3_Playwright/artifacts/

The final successful run is:

20261201_212820_9cc2c253

Available evidence includes:

- HTML test report
- JSON test results
- JUnit XML report
- Execution log
- Test attachments and screenshots

The final evidence package is distributed separately.

### Conclusion

All 12 defined UC3 end-to-end test cases passed
successfully, covering the selected delivery workflows,
security requirements and user interface scenarios.
