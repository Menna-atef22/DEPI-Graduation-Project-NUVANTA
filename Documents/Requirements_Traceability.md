# Requirements traceability matrix

Source: `NUVANTA_Requirements_Gathering.pdf`, section 3 (60 functional requirements). Status as of 2026-12-05:
**Done** = built and tested, **Partial** = part of the wording is not met (the gap is stated), **Not built** = not in the system.
Priority: M Must, S Should, C Could. Test names are classes in `tests/` (U = `Nuvanta.UnitTests`, I = `Nuvanta.IntegrationTests`, F = Vitest in `frontend/`, S = `tests/smoke/*.py` against SQL Server).

| ID | Pri | Requirement (short) | Status | Where it is / how it is tested |
|---|---|---|---|---|
| FR-AUT-001 | M | Secure login, protected sessions | Done | JWT + refresh rotation with reuse detection, lockout after 5 failures, rate limit. U `LoginLockoutTests`, `PasswordResetTests`; I `AuthorizationTests` |
| FR-AUT-002 | M | Create users, assign roles and departments | Done | `UsersController`, `UserManagementService`. U `HierarchyServicesTests`, `UserRankGuardTests` |
| FR-AUT-003 | M | Permissions checked in the backend on every request | Done | `[HasPermission]` on every endpoint. I `EveryEndpointIsGuardedTests` (all 123 endpoints: 401 without a token, 403 without the permission) |
| FR-AUT-004 | M | Data scope on every query | Done | Company isolation everywhere; own / department / company scope on purchase requests, budgets, users, dashboard, and on purchase orders, receipts, invoices and payments, which follow the department of the request they came from. Holders of the function permission (for example `PO.Manage`, `Invoice.Manage`, `Payment.Record`) see the whole company's records of that type, as procurement and finance must. Ledger, cash, suppliers, reports, audit and insights stay permission-gated by function (`Documents/DataScope_Matrix.md`). Warehouse scope behaves like department (no user-to-warehouse table). U `DataScopeTests`, `DataScopeModuleTests`, `RecordScopeTests`; I `DataScopeApiTests` |
| FR-AUT-005 | S | Default roles, customisable permissions | Done | GROUP10 seed + Roles screen. U `HierarchyServicesTests` |
| FR-AUT-006 | M | Maker-checker | Done | Budget, purchase request, payment confirmation, ledger reversal. U `ApprovalWorkflowTests`, `FinanceTests`; I `EndToEndWorkflowTests` |
| FR-AUT-007 | S | Change password, manage sessions | Partial | Change password and sign-out exist; listing / revoking own sessions does not |
| FR-BUD-001 | M | Budget for a period with total and opening cash | Done | Budget with period, total and opening cash (`Budgets.OpeningCash`, GROUP20, never negative); departments sharing a budget see their share, not the company's opening cash. U `BudgetOpeningCashTests`; E `access.e2e.ts` |
| FR-BUD-002 | M | Allocate to departments, cost centers, categories; not above the total | Done | `BudgetService.UpsertAllocations`; category picker on the screen. U `DataScopeModuleTests`; I `EndToEndWorkflowTests` |
| FR-BUD-003 | M | Reject invalid allocations; log every change with old and new values | Done | Validation + `AuditSaveChangesInterceptor` (old / new value of every changed property). U `AuditInterceptorTests`, `ValidatorTests` |
| FR-BUD-004 | M | No overspend from concurrent updates | Done | `rowversion` (GROUP13). S `concurrency.py`: 0 of 15 rounds overspent after the fix (15 of 15 before) |
| FR-BUD-005 | M | Planned, Committed, Spent, Available for every allocation | Done | `BudgetFigures`, budget detail. U `AllocationFiguresTests` |
| FR-BUD-006 | S | Limits with percentage alert | Partial | Budget risk (used % and projection) on Insights; no configurable limit and no alert |
| FR-BUD-007 | S | Budget transfers | Not built | `BudgetTransfers` table is mapped, no workflow |
| FR-BUD-008 | S | Planned against actual | Done | Report "Budget vs actual". U `ReportTests` |
| FR-REQ-001 | M | Request with item, quantity, price, department, cost center, category, justification, attachments | Done | Attachments on the request (GROUP18, 5 MB, type and content checked); the table has no category column (the item's inventory category is the nearest). U `AttachmentTests`; I `AttachmentsApiTests`; E `journey.e2e.ts` |
| FR-REQ-002 | M | Check available budget at submit and show the result | Done | The message states the requested and remaining amounts. U `AllocationFiguresTests`, `ApprovalWorkflowTests` |
| FR-REQ-003 | M | Approval workflow by amount | Done | Rules and steps (GROUP12), editable screen. U `ApprovalWorkflowTests` |
| FR-REQ-004 | M | Approve, reject, return with a comment | Done | `PurchaseRequestsController`. U `ApprovalWorkflowTests` |
| FR-REQ-005 | M | Approval inbox | Done | `GET /approvals/inbox`. U `ApprovalWorkflowTests`, `CancelTests` |
| FR-REQ-006 | M | Commit on approval, release on reject / cancel / close | Done | Reservation once on final approval; released once on cancel. U `CancelTests`; S `concurrency.py` |
| FR-REQ-007 | S | Activity timeline | Done | Steps and actions in the request detail |
| FR-REQ-008 | C | Approval delegation | Not built | |
| FR-PRO-001 | M | Suppliers and a catalog of products | Done | Suppliers; items, item categories and warehouses via the Setup screen. U `MasterDataTests` |
| FR-PRO-002 | M | Purchase order from an approved request | Done | One active order per request (unique index). U `FinanceTests`; I `EndToEndWorkflowTests`; S `verify`: 201 + 409 for two simultaneous orders |
| FR-PRO-003 | M | Goods receipt with quantity checks, partial deliveries | Done | Over-receipt refused. I `EndToEndWorkflowTests` |
| FR-PRO-004 | M | Register invoices, flag mismatches | Done | Three-way matching. U `FinanceTests` |
| FR-PRO-005 | C | Quotations | Not built | |
| FR-PRO-006 | C | PO cancellation and returns | Partial | Cancellation yes; returns no |
| FR-PRO-007 | C | Supplier portal | Not built | |
| FR-PAY-001 | M | Payment statuses Pending, Processing, Paid, Failed, Refunded | Done | Pending, Processing, Paid, Failed, Refunded (GROUP17); refund once, with reason, reverses cash, ledger and invoice. U/I `FinanceTests` |
| FR-PAY-002 | M | Sandbox simulation | Done | Method "Sandbox" |
| FR-PAY-003 | M | External transfer with reference, date, receipt | Done | Reference, date and receipt file (attachment on the payment) |
| FR-PAY-004 | M | Idempotent confirmation | Done | Unique payment reference, repeat returns the same result. U `FinanceTests`; I `EndToEndWorkflowTests` |
| FR-PAY-005 | M | Failed payment stays unpaid, reason, retry | Done | Retry is a new payment. U `FinanceTests` |
| FR-PAY-006 | M | Atomic update of cash, budget and ledger | Done | One transaction. U `FinanceTests`; S `walkthrough.py`, `payment_race.py` (0 of 8 double payments after the fix) |
| FR-PAY-007 | M | Manage cash accounts and balances | Done | Setup screen; opening balance locks once there are movements. U `MasterDataTests` |
| FR-PAY-008 | M | No real money in version 1 | Done | |
| FR-ACC-001 | M | Basic chart of accounts | Done | Seed + Setup screen. U `MasterDataTests` |
| FR-ACC-002 | M | Balanced entries from transactions | Done | `LedgerPostingService`, one entry per source. U `FinanceTests` |
| FR-ACC-003 | M | Posted entries not editable; corrections by adjusting entry | Done | Reversal creates a new entry. U `FinanceTests` |
| FR-ACC-004 | S | Reports with PDF or Excel export | Partial | Five reports, CSV export (opens in Excel) with its own permission and audit; no PDF / native Excel |
| FR-ACC-005 | C | Period closing | Not built | |
| FR-INV-001 | M | Items, units, warehouses | Done | Setup screen; SKU unique, stock-holding items cannot be deactivated. U `MasterDataTests` |
| FR-INV-002 | M | Stock increases on receipt | Done | Only through stock movements. I `EndToEndWorkflowTests` |
| FR-INV-003 | S | Stock issue and transfers | Not built | |
| FR-INV-004 | S | Low-stock alert | Done | `GET /inventory/alerts/low-stock`, dashboard count (no notification) |
| FR-INV-005 | C | Stocktaking and adjustments | Not built | |
| FR-SYS-001 | M | Role-based dashboards | Done | Seven dashboard layouts chosen by role (executive, finance, procurement, warehouse, department manager, employee, administrator): different blocks, order and shortcuts, with figures still limited by scope and permissions. V `dashboard-profile.spec.ts`; E `access.e2e.ts` |
| FR-SYS-002 | M | Audit log with old and new value, not silently deletable | Done | Interceptor (old / new), denied attempts audited, trigger blocks UPDATE / DELETE (GROUP16). U `AuditInterceptorTests`; I `DeniedAttemptsAuditTests` |
| FR-SYS-003 | S | Notifications for approvals, failed payments, low stock, budget thresholds | Partial | Approvals, decisions, orders, receipts, payments; not low stock or budget thresholds. U `NotificationTests` |
| FR-SYS-004 | S | Attachments | Done | Requests, invoices, goods receipts (delivery note), payments; stored in the database, access only through a record the user can reach |
| FR-SYS-005 | S | Filters and exports | Partial | Filters on lists; export for reports only |
| FR-SYS-006 | C | Global search, internal comments | Not built | |
| FR-AI-001 | S | Cash-flow forecast | Done | Rule-based trend with due invoices. U `InsightsTests` |
| FR-AI-002 | S | Probability a department exceeds its budget | Done | Used % and end-of-period projection (rule-based). U `InsightsTests` |
| FR-AI-003 | S | Anomaly detection with a reason | Done | Four rules, each states why; no machine-learning model. U `InsightsTests`; I `InsightsApiTests` |
| FR-AI-004 | S | Natural-language assistant on permission-checked data | Not built | The help chatbot answers from curated help text only (Stage 6 scope) |
| FR-AI-005 | M | AI only suggests, never acts | Done | Insights are read-only; reviews are human decisions |
| FR-AI-006 | S | Store AI recommendations with source and date | Partial | Alert reviews are stored; the alerts themselves are computed on demand |

**Count (60):** Must 36 = 36 Done, none Partial, none Not built. Should 17 = 8 Done + 6 Partial + 3 Not built. Could 7 = 1 Partial + 6 Not built.

## Additions beyond the requirements

Built during implementation and not asked for by the 60 requirements. They are also recorded, with the same IDs, in the addendum of `NUVANTA_Requirements_Gathering.pdf`.

| ID | Category | What was added | Where | Verified by |
|---|---|---|---|---|
| NFR-SEC-03 | Security | Account lockout: five failed sign-ins lock the account for 15 minutes (settings Auth:MaxFailedAttempts and Auth:LockoutMinutes). The answer never says whether the e-mail exists. | AuthService, GROUP15 (Users.FailedLoginCount, Users.LockoutEndUtc) | LoginLockoutTests |
| NFR-SEC-04 | Security | Rate limiting: sign-in, forgot-password and reset-password share 10 requests a minute per client; the help assistant has its own limit. The answer is HTTP 429 with code RATE_LIMIT_EXCEEDED. | AuthenticationExtensions (AuthRateLimit, ChatRateLimit) | Seen in the Docker and browser runs; ChatTests |
| NFR-SEC-05 | Security | Password reset by e-mail: generic answer for any address, single-use token that expires, a new request cancels the older ones, the link goes out by SMTP and opens on the address the user came from (anything not trusted falls back to App:PublicBaseUrl). The token is returned in the response only in Development. | AuthService, ResetLinkBase, SmtpEmailSender | PasswordResetTests, EmailRoutingTests, reset.e2e.ts |
| NFR-SEC-06 | Security | Self-registration is switched off by default (Auth:AllowSelfRegistration); users are created by an administrator. | AuthService, appsettings | Default documented in Security_Checklist.md |
| NFR-SEC-07 | Security | Browser and transport protections: Content-Security-Policy, HSTS, no-store on API answers, explicit CORS origins outside Development, forwarded headers trusted only behind nginx; errors are problem+json with code and traceId and no stack trace outside Development. | API middleware, nginx.conf | CacheHeadersTests, ForwardedHeadersTests |
| NFR-AUD-02 | Auditability | Denied attempts are audited: an HTTP 403 is written as `<Controller>.<Action>`.Denied with the actor and time. Audit rows cannot be updated or deleted: a database trigger refuses both (GROUP16). | Audit filter, GROUP16 (TR_AuditLogs_Immutable) | DeniedAttemptsAuditTests, AuditInterceptorTests |
| NFR-INT-02 | Financial integrity | Business rule: one active purchase order per purchase request (unique index); a second order for the same request is refused with CONFLICT. | GROUP15 (UX_PurchaseOrders_Request_Active) | Two simultaneous orders for one request on SQL Server: one wins |
| FR-SYS-007 | Administration | Reference data management: API and Setup screen for items, warehouses, cash accounts, financial periods, expense categories, cost centers and the chart of accounts. Records in use are locked (currency and opening balance of an account with movements, period dates once budgets exist). | MasterDataService, MasterDataController, features/setup | MasterDataTests, setup.spec.ts |
| FR-SYS-008 | Operations | Health: GET /api/v1/health for liveness, and database diagnostics (probes on every mapped table) for holders of the System.Health permission. | HealthController, DatabaseDiagnosticsService, GROUP15 | Docker start-up wait in CI |
| FR-SYS-009 | Usability | In-app help assistant (the round ? button): answers from curated help text only, needs sign-in, rate limited; it does not read company data. | ChatController, features chat-panel, Documents/Chatbot_User_Guide.md | ChatTests, chat-panel.spec.ts |
| NFR-OPS-01 | Deployment | Docker Compose stack: SQL Server, db-init (applies the SQL scripts in order, idempotent, waits for the server), the API, nginx serving the Angular app and proxying /api, and Mailpit as a local inbox. | docker-compose.yml, database/docker-init.sh, frontend/nginx.conf | CI job docker-stack; tests/smoke/*.py |
| NFR-OPS-02 | Deployment | E-mail delivery without cost: every message lands in the Mailpit inbox (http://localhost:8025); real addresses are also relayed through the SMTP server given in MAIL_RELAY_* (for example Gmail with an App password). The seeded @advancedtech.com users never leave the machine. | EmailRouting, SmtpEmailSender, docker-compose.yml, .env.example | EmailRoutingTests, reset.e2e.ts |
| NFR-TST-02 | Quality | Quality gates in CI: Release build with warnings as errors, ESLint with the Angular rules, Vitest, xUnit unit and HTTP integration tests, the real-database scenario and race checks, 22 Playwright browser tests, a scan for committed secrets. | .github/workflows/ci.yml, frontend/e2e, tests/smoke | CI runs on every push |
| NFR-LOC-01 | Localisation | The company works in Egyptian pounds (EGP): the sample company is in Cairo and every amount carries its currency code. Budgets and cash accounts keep their own code. | GROUP19 and seeds in GROUP1 to GROUP7 | Tests, smoke scripts and seed data use EGP |
| FR-AUT-008 | Authorization | Data scope also covers purchase orders, goods receipts, supplier invoices and payments: they follow the department of the request they came from, and holders of the function permission see the whole company. Documented per module in DataScope_Matrix.md. | RecordScope | RecordScopeTests, DataScopeApiTests |

### Open items of the requirements document, answered

| # | Open item | Answer |
|---|---|---|
| 1 | Type of company | A general trading and services company (the sample company Advanced Technology LLC). No manufacturing workflows in Phase 1. |
| 2 | Single or multi-company | Single company in the first version. Company isolation is still enforced on every read and write, so a second company would not see the first. |
| 3 | Users and data volume | Not fixed. Lists are paged in the database; tested with seed data and the scenario scripts. No load test was run, so the RTO / RPO and availability numbers stay open. |
| 4 | Approval limits and Maker-Checker exceptions | Approval tiers at 50,000 and 250,000 (chain of approvers per tier, GROUP12). No Maker-Checker exception was implemented: the creator of a request, invoice or payment never approves it (MAKER_CANNOT_APPROVE). |
| 5 | Arabic / English and supplier portal | Not in the first version: the interface is English and there is no supplier portal (FR-PRO-007). |
