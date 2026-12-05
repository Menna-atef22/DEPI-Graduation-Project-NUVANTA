# Defect register

Severity follows Stage 8: **Critical** data exposure, privilege escalation, data corruption; **High** major workflow broken or important security weakness; **Medium** partly works with a workaround; **Low** minor. Release gate: no open Critical or High without formal risk acceptance. Updated 2026-12-05.

## Fixed

| ID | Sev | Defect | Found by | Fix (commit) |
|---|---|---|---|---|
| D-01 | High | Creating a budget always answered 400 (stray `;`) | Code audit | 0b94350 |
| D-02 | Critical | Endpoints had no authorization by default | Code audit | Fallback policy + permissions, c8755ae |
| D-03 | Critical | Another company's records readable by id; identity taken from the request | Code audit | Company scope, identity from the token, f1f454a |
| D-04 | High | Payment confirmation did not save the invoice status | First integration test | Tracked entities, eee1738 |
| D-05 | High | Receipt computed column broke inserts on SQL Server (`OUTPUT` clause) | First SQL Server run | `UseSqlOutputClause(false)` |
| D-06 | Critical | Two approvals at once overspent an allocation (15 of 15 rounds) | `concurrency.py` | `rowversion`, d045711 |
| D-07 | High | Two payments created at once both passed the balance check (8 of 8) | Review | Invoice row version on create, 1487137 |
| D-08 | Critical | Anyone on the internet could self-register into any company | Review | Disabled by default, 201e0a8 |
| D-09 | Critical | `/companies` listed and returned every company | Review | Own company only, e1fa688 |
| D-10 | High | Behind nginx every user shared one rate limit and the audit IP was the proxy | Review | Forwarded headers, c3bfb3a |
| D-11 | Critical | Role data scope was stored but never enforced (an employee saw every request) | Review | `IDataScopeService`, 106f0a8 |
| D-12 | High | Password reset impossible outside Development (no email, no page) | Review | Email + pages, c3c4e03 |
| D-13 | High | A user could edit, deactivate or re-role someone ranked above them; an admin could give themselves CEO | Review | Rank guard, e0d46c9 |
| D-14 | Medium | An approved request could not be cancelled, so its commitment stayed forever | Review | Cancel + release once, 645d962 |
| D-15 | Medium | No account lockout; two purchase orders for one request possible at once; diagnostics open to any user | Review | GROUP15, ba10cdb |
| D-16 | High | Tailwind loaded from a third-party CDN in a page holding tokens; no CSP | Review | 75a42c8 |
| D-17 | Medium | Lists loaded every row and paged in memory | Review | Database paging, 107bbcd |
| D-18 | Medium | `db-init` failed after a restart (SQL Server answers before its databases start; also CRLF script) | Docker run | 6cd9593, 107bbcd |
| D-19 | High | Audit log kept only the new values; denied attempts not audited; rows could be deleted | Requirements check | Interceptor + trigger, d2c6f09 |
| D-20 | High | Reference data (items, warehouses, cash accounts, periods, accounts) could not be created | Requirements check | Master data API and Setup screen, 8ca14a1, eb12fc0 |
| D-21 | Medium | Budget figures not shown per allocation; budget-check message without amounts | Requirements check | d360058 |
| D-22 | Low | API answers cacheable; no HSTS | Requirements check | 55dab62 |
| D-23 | Low | Expense category could not be chosen for an allocation | Requirements check | Category picker |
| D-24 | Low | A probe row stayed in the development audit log after testing the protection (rows can no longer be deleted) | Test of D-19 | Removed by rebuilding the development database (2026-12-05) |

## Open (accepted or scheduled)

| ID | Sev | Item | Decision |
|---|---|---|---|
| O-01 | Medium | Platform Administrator can create a CEO user (see `Security_Checklist.md`) | Accepted for Phase 1; audited |
| O-02 | Medium | Payment statuses lack Processing and Refunded (FR-PAY-001) | Closed: Processing and Refunded added, "Completed" renamed Paid (GROUP17) |
| O-03 | Medium | No attachments (request documents, payment receipt) (FR-REQ-001, FR-PAY-003) | Closed: attachments on requests, invoices, receipts and payments (GROUP18) |
| O-04 | Medium | No browser end-to-end tests (Stage 8 deliverable) and no `npm run lint` | Closed: Playwright suite (12 tests) in CI and `npm run lint` in CI |
| O-05 | Low | Warehouse officers see every warehouse (no user-to-warehouse table) | Needs `UserWarehouses`; documented |
| O-06 | Low | Request keeps status Approved after an order is created (spec names ConvertedToPO) | One active order per request is enforced instead |
| O-07 | Low | Goods receipt has no "damaged" quantity (the table has no column) | Schema limit |
| O-08 | Low | Lists of purchase requests, budgets, users and stock are still paged in memory | Fine at this size |
| O-09 | Low | Not built: budget transfers, period close, stock issue / transfer, delegation, PDF / Excel export, session list, low-stock and budget-threshold notifications | Should / Could items |
