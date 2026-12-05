# Release notes: NUVANTA Phase 1 release candidate (2026-12-05)

Documents: the Requirements Gathering, System Design, Implementation and ERD / Schema PDFs carry an addendum (stamped on page 1) that records what was added or changed after they were written; `Requirements_Traceability.md` lists the same additions.

Stack: ASP.NET Core 10 Web API, EF Core 10, SQL Server; Angular 22; nginx; Docker Compose. Database scripts GROUP1 to GROUP20.

## What the release contains

- **Access**: login with refresh rotation, lockout, rate limits, password reset by email, role / permission / data-scope authorization on every endpoint, maker-checker.
- **Budgets**: periods, drafts, allocations by department, cost center and expense category, submit / approve / reject / cancel, figures per budget, department and allocation.
- **Purchasing**: requests with an amount-based approval chain, inbox, cancel with release of the commitment, suppliers, purchase orders, goods receipts with stock movements.
- **Finance**: supplier invoices with three-way matching, sandbox and external payments with idempotent confirmation, cash accounts and transactions, balanced ledger with reversal, five reports with CSV export.
- **Governance**: audit log with old and new values (tamper-proof), notifications, dashboards, help chatbot, rule-based insights (anomaly alerts with review, budget risk, cash forecast).
- **Setup screen**: financial periods, expense categories, cost centers, item categories, items, warehouses, cash accounts, chart of accounts.
- **Operations**: Docker Compose stack, CI with a Docker end-to-end job, deployment guide.

## Changes since the first full build (2026-12-05)

Security: anonymous self-registration off; `/companies` limited to your own company; real client address behind nginx; role data scope enforced; rank guard in user management; account lockout; content-security-policy and no third-party scripts; no-store API answers; HSTS; CORS origins explicit outside development.
Features: password reset email and pages; cancel purchase requests and budgets; per-allocation figures; audit with old / new values and denied attempts; reference-data management; database paging; one active order per request.
Fixes: concurrent payments and purchase orders; `db-init` after a restart.
Details and commits: `Defect_Register.md`.

## Database migration record for this release

Apply GROUP15 to GROUP20 to any database that has GROUP1 to GROUP14 (GROUP17 renames Completed payments to Paid; GROUP18 adds the attachment tables, GROUP19 converts SAR to EGP, GROUP20 adds opening cash to budgets). Nothing is dropped or rewritten.

## Known limitations

See `Defect_Register.md` (open items) and `Requirements_Traceability.md`. In short: no attachments, no PDF / native Excel export, no browser end-to-end tests, payment statuses are Pending / Completed / Failed, no budget transfers or period close, warehouse users are not restricted to one warehouse.

## Smoke-test report (2026-12-05)

Run on the Docker stack through nginx (SQL Server in a container, clean database built by GROUP1 to GROUP20) and on a local SQL Server Express.

| Test | Result |
|---|---|
| Site and `/api/v1/health` | Pass |
| Full scenario (`walkthrough.py`) | Pass, balanced journal, audit rows written |
| Budget race, payment race, simultaneous purchase orders | Pass (0 overspend, 0 double payment, one order created) |
| Cancel an approved request releases its commitment | Pass |
| Lockout after 5 wrong passwords | Pass (423) |
| Registration without a token | Refused (403 `REGISTRATION_DISABLED`) |
| Security headers through nginx (CSP, Permissions-Policy, COOP, nosniff, frame deny) | Present |
| Cold start of the stack three times | Pass |
| Production mode hides Swagger / OpenAPI | Pass (401 without a token) |

Not run: a TLS-terminated deployment, a real SMTP provider such as Gmail (the email path is tested end to end against the bundled Mailpit receiver, including the single-use link), a load test.

Release approver: ____________________   Operator: ____________________   Date: ____________
