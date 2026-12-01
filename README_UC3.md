# UC3 – Manage Deliveries (integration starter)

Target: exact uploaded Team7_SE_SaigonBite-main repository, .NET 10 / EF Core 10 / SQL Server. Do not overlay onto a different branch without reviewing diffs. The Part 2 RAR uses a different schema; this package targets the GitHub SQL file only.

## Setup
1. Copy the patch folders `SaigonBite`, `database`, and `tests` into a **separate copy** of the repository (back up any changed files first). Do not delete the original database.
2. From repository root, in Windows PowerShell: `powershell -NoProfile -ExecutionPolicy Bypass -File .\database\Setup-UC3.ps1 -ServerInstance '.\MSSQLSERVER02'` (change instance to match SSMS). This creates SaigonBiteUC3Dev, installs stored procedures and seeds 5 accounts + 3 Ready orders. If setup partially fails, inspect the isolated database; do not blindly rerun or drop an existing shared database. The script refuses an existing isolated DB.
3. Set `$env:ConnectionStrings__DefaultConnection = 'Server=.\MSSQLSERVER02;Database=SaigonBiteUC3Dev;Trusted_Connection=True;TrustServerCertificate=True;Encrypt=False'` in the same terminal. `dotnet restore .\SaigonBite.sln`, `dotnet build .\SaigonBite.sln --no-restore`, `dotnet run --project .\SaigonBite\SaigonBite.csproj`.
4. Open http://localhost:5104/health/db then /Account/Login. Demo logins: uc3.admin, uc3.shipper1, uc3.shipper2, uc3.kitchen, uc3.local. Password for all: UC3Demo!2026. Local only; do not deploy or use these accounts in a shared production database.
5. Assign COD to shipper1 and online order to shipper1; leave a third order unassigned or assign to shipper2. Log out, log in as shipper1, start delivery, create/edit/discard drafts; complete COD with checkbox, fail online with reason. Check History, finalized notes, and Admin review queue. Verify shipper2 cannot access shipper1 data. Admin/Kitchen/Shipper protected; Customer screens are still original mock UI. Account registration needs to be merged with account owner (PBKDF2 format: SHA256, 600000 iterations, 16-byte salt, 32-byte hash).
6. Run SQL assertions: `powershell -NoProfile -ExecutionPolicy Bypass -File .\database\Setup-UC3.ps1 -ServerInstance '.\MSSQLSERVER02' -TestsOnly`. Tests add two separate orders; only use the isolated database. Record actual output, not an assumed PASS.

## Scope and limitations
- UC3 service and UI use the real repository DB and authenticated actor ID. Existing procedures retain atomic COD/status/history/note updates. Added reason guard and reassignment policy: READY only, no reassignment if a draft exists. Availability uses ShipperProfiles.IsAvailable; no one-order capacity rule is assumed.
- Failed review queue is read-only; online paid orders move to REVIEW, no refund occurs. Part 2 RAR has a fuller administrative review and refund schema, which needs a team-approved migration/merge. No customer notification delivery or customer tracking integration is included. Other use cases, real payment sandbox, reports and full bilingual UI are not completed by this package.
- Existing login UI is replaced with a real local demo login. Coordinate with the authentication/UC1 owner; do not overwrite their registration or existing authentication work. Existing Admin dashboard and Kitchen actions remain mock. Role switch removed; use logout/login instead. Local HTTP is for development only; production requires HTTPS, secure deployment, limited SQL privileges, rate limiting, and team-approved auth configuration.
- `tests/Test-SaigonBiteDatabase.ps1` fixes a stale schema filename in the original repo; its assertions test the original schema, not the UC3 overlay. Use Setup-UC3.ps1 -TestsOnly for the overlay.
- Not compiled or executed against SQL Server here (no .NET SDK or SQL Server runtime). Verify on Windows before merge. This is a source patch, not a verified final release. Update Part 2/3 diagrams, change justification, RTM, test results and AI log. Tier 4 is not established by this patch; complete required sandbox/dashboard and browser automation at team level.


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
