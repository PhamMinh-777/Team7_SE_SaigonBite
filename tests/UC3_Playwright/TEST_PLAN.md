# UC3 automated browser test plan

All verdicts pending actual execution. One Playwright test can contain multiple assertions. Fixtures use the existing simulated SQL order/payment services.

| Test | Requirements | Expected result |
|---|---|---|
| E2E-01 | Authentication | Invalid password rejected; Admin and both Shippers login correctly |
| E2E-02 | Security | Guest GET and six POST requests redirect to Login |
| E2E-03 | Security | Cross-role GET and POST return 403, browser GET displays branded Access Denied |
| E2E-04 | FR20–24, FR26–27, BR14/15 | Assign, valid pickup, reject direct Ready→Delivered and duplicate pickup; reject missing COD, then complete; one exact confirmed cash record and six history entries; reject terminal transition |
| E2E-05 | FR25, FR27, BR15 | Failed COD with reason; no cash record, payment pending, history displays Failed |
| E2E-06 | FR25, A-02 | Failed prepaid MOMO → REVIEW, no refund, Admin can see reason |
| E2E-07 | FR28, A-03 | Create/read/update same NoteId, discard separate draft, finalize retained note, reject direct update/delete of finalized note |
| E2E-08 | FR21, FR22–26, FR28, security | Missing token rejected on StartDelivery; other shipper cannot view or mutate order or notes; legitimate owner succeeds; snapshots unchanged on refusals |
| E2E-09 | FR27, usability | Search, filter, paginate six entries per page, EN/VI switch |
| E2E-10 | Usability | No document horizontal overflow at 360/768px for four UC3 screens |
| E2E-11 | FR23, BR14 | Successful MOMO delivery requires no COD checkbox or cash record |
| E2E-12 | BR15, usability | Cancel confirmation leaves DB unchanged and button enabled; subsequent confirmation succeeds |

Actual results: import `results.json`/`junit.xml` from an actual test run; do not report a fabricated PASS. Add FR/NFR identifiers from the team's final RTM if different from the IDs used here.
