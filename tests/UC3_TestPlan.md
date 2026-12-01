# UC3 Test Plan / RTM starter
All actual results and verdicts are Pending until the tests have been executed. SQL assertions in database/UC3_Tests.sql; manual UI tests below.

| Test ID | FR / BR | Input / action | Expected result | Actual / verdict |
|---|---|---|---|---|
| UC3-T01 | FR20 BR15 | Assign PLACED | Reject 50042 | Pending |
| UC3-T02 | FR22 BR15 | Unassigned pickup | Reject 50033 | Pending |
| UC3-T03 | FR20 NFR4 | Shipper assigns | Reject 50040 | Pending |
| UC3-T04 | FR26 BR15 | READY to DELIVERED | Reject 50034 | Pending |
| UC3-T05 | FR21/26 BR15 | Other shipper pickup | Reject 50033 | Pending |
| UC3-T06 | FR20/28 A-03 | Reassign with draft | Reject 50043 | Pending |
| UC3-T07 | FR26 BR15 | Duplicate pickup | Reject 50034 | Pending |
| UC3-T08 | FR24 BR14 | Deliver COD without cash | Reject 50036 | Pending |
| UC3-T09 | FR20 BR15 | Reassign after pickup | Reject 50042 | Pending |
| UC3-T10 | FR26 BR15 | DELIVERED to FAILED | Reject 50034 | Pending |
| UC3-T11 | FR28 A-03 | Edit finalized | Reject 51005 | Pending |
| UC3-T12 | FR28 A-03 | Discard finalized | Reject 51007 | Pending |
| UC3-T13 | FR25 BR15 | Failed without reason | Reject 50039 | Pending |
| UC3-T14 | FR23/24/27 BR14/15 | COD delivered with cash | Status DELIVERED, PAID, cash/history rows | Pending |
| UC3-T15 | FR25/27 A-02 | Online order fails | FAILED, REVIEW, history, no refund | Pending |
| UC3-T16 | FR28 A-03 | Create/edit/discard/finalize | Correct note states and content | Pending |
| UC3-UI01 | FR20/21 | Admin assigns shipper1 | Only shipper1 sees delivery | Pending |
| UC3-UI02 | FR21 NFR4 | Login as shipper2 | Other shipper orders absent | Pending |
| UC3-UI03 | NFR4 | Unauthenticated/incorrect role access | Login redirect or 403 | Pending |
| UC3-UI04 | NFR4 | POST missing antiforgery token | HTTP 400 | Pending |
| UC3-UI05 | FR27/28 | Complete/failed delivery, refresh | History persists; finalized note read-only | Pending |
| UC3-UI06 | NFR3 | 360 / 768 / 1366 px and EN/VI | Verify layout and record untranslated labels | Pending |

RTM: map FR20 to AdminController.AssignShipper / DeliveryService.AssignAsync / usp_AssignShipper; FR21/27 to OrdersAsync, HistoryAsync and Views; FR22–26 to TransitionAsync / usp_ChangeOrderStatus; FR28 to NotesAsync, SaveNoteAsync, DiscardNoteAsync and associated procedures. Cite UC3 design diagrams, BR14/15 and A-01/02/03. Add real evidence after local runs.
