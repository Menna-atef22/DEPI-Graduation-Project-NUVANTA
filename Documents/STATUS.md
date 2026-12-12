# NUVANTA — Project Status

Last updated: 2026-12-12. The team PDFs (Requirements Gathering, System Design, Implementation, ERD, Schema) have an addendum with the additions and deviations; the same list is in `Requirements_Traceability.md` (section "Additions beyond the requirements").
Build: `dotnet build Nuvanta.slnx` → 0 errors, 0 warnings. Tests: 217 unit + 62 HTTP integration (backend), 89 Vitest (frontend), 22 Playwright browser tests (against the Docker stack, in CI), all passing; ESLint clean.
GROUP1–20 and the whole demonstration have been run against a real SQL Server Express (`tests/smoke/walkthrough.py` passes, UI checked against it); the first run found and fixed a computed-column/OUTPUT bug. The automated integration tests still use an in-memory database, and the Docker stack was run once and verified (see below).

How to use this file: pick the next task, implement it, run build + tests, commit (one commit per task), push to `main`,
then record it here with the commit hash. Claude leads and does the git steps itself (user's decision, 2026-12-05; see CLAUDE.md).

> The authz plan in `Instructor_Specs/WhatsApp Image … 4.07.54 PM.jpeg` names its work packages as
> `feature/...` branches. **We no longer create branches** — treat those names as task names only.

---

## ✅ Done

**Database & Domain**
- 45 entities + Fluent API configurations (41 original + `RefreshToken`, `PasswordResetToken`, `Notification`, `ApprovalRuleStep`, `AnomalyReview`), `GenericRepository<T>`, `UnitOfWork` with transactions.
- SQL scripts GROUP1–20 (GROUP17 payment statuses, GROUP18 attachments, GROUP19 currency EGP, GROUP20 budget opening cash). All 36 Must requirements are Done: data scope on orders / receipts / invoices / payments (`RecordScope`), opening cash on budgets, seven role-based dashboards. Forgot-password sends real email: every message to the Mailpit inbox in Docker (http://localhost:8025), real addresses also through `MAIL_RELAY_*` (Gmail App password); link origin trusted-or-fallback (`ResetLinkBase`); covered by `EmailRoutingTests` and `frontend/e2e/reset.e2e.ts`. **GROUP11** (finance unique indexes + `Notifications`), **GROUP12** (`ApprovalRuleSteps` + proposed approval tiers) **GROUP13** (`rowversion` columns), **GROUP14** (`AnomalyReviews`) and **GROUP15** (login lockout columns, one-active-order index, `System.Health`) **GROUP16** (audit log protection), **GROUP17** to **GROUP20** **must be run on every database** before the new endpoints work.

**Authentication (Person 1)** — all 8 endpoints at `/api/auth/*` and `/api/v1/auth/*`.

**Security / Authorization (Person 2)**
- P1.1 every endpoint requires login by default (fallback policy); public: auth, `GET /api/health`, OpenAPI in Development. (c8755ae)
- P1.2 `[HasPermission("X.Y")]` + policy provider + handler on every action, names from the GROUP10 catalogue. (c8755ae)
- P1.3 company data scope: by-id lookups of another company's data return 404; lists use the JWT company. (f1f454a)
- P1.4 `userId` / `companyId` always come from the JWT (`ApiControllerBase`); identity fields in request DTOs are `JsonIgnore`d. (f1f454a)
- P1.6 roles: cannot define/modify a role above your own level, cannot grant permissions you do not hold. (f1f454a)
- P1.7 teammate's connection string removed from `appsettings.json`. (8057e9e)
- P2.5 audit rows for every successful POST/PUT/PATCH/DELETE (`AuditActionFilter`, secrets redacted). (3a233b0)

**Core APIs**
| Module | Endpoints |
|---|---|
| 1. Departments & cost centers | 6 / 6 |
| 2. Budgets | 10 / 10 |
| 3. Purchase requests + approvals inbox | 9 / 9, amount-based chain (direct manager → CFO → CEO), one person cannot satisfy two levels (1e84d5e) |
| 4. Suppliers & purchase orders | 9 / 9 |
| 5. Goods receipt & inventory | 6 / 6 |
| 6. Supplier invoices & payments | 9 / 9 — 3-way matching, idempotent payments, maker-checker on confirm (eee1738) |
| 7. Cash transactions & ledger | 6 / 6 — balanced posting, one entry per source, reversal by new entry (eee1738) |
| 8. Dashboard, notifications, audit | 7 / 7 (dcd3782) |
| Approval rules (authz plan #9) | `/api/v1/approval-rules` CRUD + activate/deactivate (1e84d5e) |

**API quality (P3):** FluentValidation + standard error contract (`code`, `traceId`, `errors`), Bearer in Swagger, `problem+json` for 401/403/500, routes unified to `/api/v1/...` (`/api/health` kept), 0 build warnings. Verified on a running API: 401 without token, 403 without permission, 401 for a forged token, 400 with field errors.

**Tests:** see the header. Integration tests drive the spec's end-to-end demonstration over HTTP; the first run caught a real bug (payment confirmation did not save the invoice status).

**Frontend (Angular)** — real login, session in `sessionStorage`, bearer interceptor with single-flight refresh, guards, permission-aware menu, notification bell, and pages for: dashboard (live KPIs), budget, purchase requests, approvals inbox, suppliers + purchase orders + goods receipt, inventory, invoices (3-way match), payments (confirm/fail), ledger (reversal), users, notifications, settings. Administration screens: approval-rules editor, audit-log viewer, organization (departments + cost centers), roles and permission matrix, manual cash transactions (Ledger > Cash), supplier editing. Help-assistant chat panel (session-only).

**Reports and export** — `GET /api/v1/reports` and `/reports/{id}`: budget vs actual, spend by supplier, payables aging, cash flow, trial balance. JSON for the screen; `?format=csv` downloads an Excel-ready CSV (UTF-8 BOM, formula-injection safe) and needs the separate `Report.Export` permission; every export is audited. Checked on SQL Server: the trial balance balances.

**Rule-based insights (the `AI.*` permissions)** — `/api/v1/insights`, page **Insights**. No machine learning and no external AI service (none is approved): fixed, explainable statistical rules, each alert names its rule and reason, thresholds in the `Insights` config section.
- *Anomaly alerts* (`AI.View`; review needs `AI.Review`): `LARGE_PAYMENT` (more than 3× the supplier's average earlier payment, ≥ 3 earlier), `DUPLICATE_INVOICE` (same supplier and total within 30 days), `NEAR_APPROVAL_LIMIT` (within 5% below an approval limit), `SPLIT_REQUESTS` (several small requests by one person for one department within 7 days that together pass the first limit). Alerts are computed on demand; only the decision (Confirmed / Dismissed + note, one per alert) is stored in `AnomalyReviews`. Dismissing needs a reason, the maker of a transaction cannot review the alert about it, and a review of anything that is not a current alert of the caller's company is 404.
- *Budget risk*: per department, used % and a projection to the end of the period (High at 90% used or a projection above 100%).
- *Cash forecast*: per currency, balance today, recent average daily in/out, expected balance in 7–90 days, and cash left after the invoices due in that window.
- Checked on SQL Server: the rules found the duplicate invoices and the split requests my own smoke runs created; the employee and the read-only auditor get 403 on review.

**Data scope inside a company** (`Documents/DataScope_Matrix.md`) — `Roles.DataScope` is now enforced: Own / Department / Company / All for purchase requests, budgets, users and the dashboard overview, with the exemptions the matrix lists (approvers, procurement, budget owners). Warehouse scope behaves like Department until users can be assigned to warehouses. Other modules are permission-gated by function.

**Security review fixes (2026-12-05)** — anonymous self-registration is disabled by default (`Auth:AllowSelfRegistration`); `/companies` shows only the caller's own company; the API trusts nginx's `X-Forwarded-For` in Docker (`ForwardedHeaders:Enabled`) so rate limits and the audit IP are per real client; password reset now works end to end: a link is emailed over SMTP (`Email:*` settings, `IEmailSender`), the new Forgot / Reset password pages exist, a new request cancels earlier links, and the token is returned in the response only in Development.

**Review fixes, second batch (2026-12-05)** — a user cannot change someone ranked above them (edit, deactivate, re-role, re-point manager) nor their own roles; purchase requests can be cancelled by the requester (Draft / Returned / PendingApproval, or Approved without an active order) and the reservation is released exactly once, and a never-approved budget can be cancelled by its creator (`POST .../cancel`, buttons on both pages); 5 wrong passwords lock an account for 15 minutes (423 `ACCOUNT_LOCKED`; a password reset or reactivation unlocks; `Auth:MaxFailedAttempts`, `Auth:LockoutMinutes`); two simultaneous purchase orders for one request: one wins, the other gets 409 (filtered unique index, `UniqueViolationException`); `GET /health/database` needs `System.Health` (technical administrators) and now probes all 46 tables. Verified in Docker through nginx on SQL Server.

**Paging in the database (2026-12-05)** — `IGenericRepository.GetPageAsync` filters, orders, counts and cuts one page in SQL. Audit log, payments, supplier invoices, journal entries, cash transactions, purchase orders, suppliers, departments, inventory items, stock movements and notifications use it (20 filtered list calls checked on SQL Server). Still in memory because their scope or join rules are applied in code: purchase requests, budgets, users, stock balances and the approval inbox; fine at this scale, to be moved if the data grows.

**Frontend hardening (2026-12-05)** — `index.html` no longer loads Tailwind's browser runtime from a third-party CDN (Tailwind was already compiled from `styles.css`), the Google Fonts import is gone (system font stack), and the production build has no inline script or style in `index.html`. nginx now sends a Content-Security-Policy limiting scripts, fonts, images and API calls to the site's own origin, plus Permissions-Policy and Cross-Origin-Opener-Policy. Checked in a browser under the same headers: login and reset pages render, no console errors, every resource comes from one host.

**Concurrency (race conditions)** — optimistic locking with `rowversion` on `Budgets`, `BudgetAllocations` and `SupplierInvoices` (GROUP13). Reserving budget touches the allocation, so two approvals on the same allocation collide: one wins, the other gets `409 CONCURRENCY_CONFLICT`. `tests/smoke/concurrency.py` reproduced the overspend before the fix (15/15 rounds committed 80,000 on a 60,000 allocation) and shows 0/15 after. Creating a payment touches the invoice too, so two payments created at the same instant for one invoice collide the same way (`tests/smoke/payment_race.py`: 8/8 rounds accepted both before the fix, 0/8 after; the loser gets `409 CONCURRENCY_CONFLICT`).

**Stage 6 chatbot** — `POST /api/chat/messages`: answers only from a curated, versioned knowledge base (no AI provider is approved; the interface is ready for one), refuses actions/data/SQL/prompt-injection, per-user rate limit, message text not audited. See `Documents/Chatbot_User_Guide.md`.

**Stage 8/9** — HTTP integration tests, GitHub Actions CI (`.github/workflows/ci.yml`), Dockerfiles + `docker-compose.yml` (run and verified 2026-12-05, see Docker below), README with setup.

---

## ❌ To do — by priority

### 🟠 P2 — all done (see Done above)
- [x] **P2.1** (0b94350) `BudgetsController.create` stray `;` fixed.

### 🟡 P3 — all done (see Done above)

### Remaining work (nothing here blocks the core flow)
- [x] **R2 Docker** (2026-12-05): `docker compose up --build` builds all images, `db-init` applies GROUP1–14, the stack serves the SPA and the API through nginx, `tests/smoke/walkthrough.py` passes against it (same numbers as the local run), Production hides Swagger. Found and fixed: `db-init` ran GROUP1 again after a restart because a failed schema check (SQL Server error 904 while its databases start) was read as "no schema" (it now retries until the check succeeds; 3 cold starts in a row verified); a CRLF `docker-init.sh` kills `db-init` (the committed file is LF; only a working copy rewritten on Windows broke). Docker Engine runs in a separate WSL2 distro `nuvanta-docker` on `D:\wsl` because `C:` has little free space; it stops when no WSL session is open (see README).
- [ ] **R4 Not built (Should / Could, listed in `Defect_Register.md` O-09):** PDF / native Excel export (reports export CSV), budget transfers, period close, stock issue / transfer, approval delegation, session list, low-stock and budget-threshold notifications.
- [x] **R5 Frontend e2e** (Playwright, 22 tests, in the `docker-stack` CI job): sign-in, role menus, role dashboards, request journey with attachment, forgot password through the Mailpit inbox.

---

**Delivery set (2026-12-12):** all six items the instructor asked for are in the repository (see the Deliverables table in the README): project documentation PDF, API documentation (136 endpoints), presentation (18 slides with speaker notes) and a one-slide overview, plus `Demo_Script.md` and `Discussion_QA.md` for the discussion. Authentication code now sits in an `Authentication/` folder in each backend layer. The ERD images moved from `database/` to `Documents/Database/`.

**XML documentation (2026-12-12):** every public type, constructor and method in the four backend projects has XML doc comments (controller actions also state their route and required permission). `GenerateDocumentationFile` is on, so a missing comment on a type or method fails the `-warnaserror` build. Plain properties of entities, DTOs and EF configurations are exempt through a file-level `#pragma warning disable CS1591`; their names are self-describing and the type above them is documented.

## Requirements check against the documents (2026-12-05)

The full matrix is `Documents/Requirements_Traceability.md` (60 requirements: Must 36 = 36 Done; Should 17 = 8 Done + 6 Partial + 3 Not built; Could 7 = 1 Partial + 6 Not built). All 63 endpoints of the core API specification exist; every endpoint refuses no token and no permission (test over all 123 endpoints); measured coverage of financial / workflow / permission logic 82.5% (target 70%); slowest API call 50 ms; the UI works at phone width.

Fixed after the first comparison: audit log with old and new values, denied attempts audited, rows protected from UPDATE / DELETE (GROUP16); Planned / Committed / Spent / Available per allocation; the budget-check message with amounts; reference data management (items, warehouses, cash accounts, periods, expense categories, cost centers, chart of accounts: API and Setup screen); expense category picker; no-store API answers, HSTS, explicit CORS origins; Stage 8 / 9 documents (`Test_Plan_and_Report.md`, `Security_Checklist.md`, `Defect_Register.md`, `Deployment_Guide.md`, `Release_Notes.md`); Docker end-to-end job in CI.

Still not met (all Should / Could, each with a decision in `Defect_Register.md`): budget transfers, period close, stock issue / transfer, delegation, PDF / native Excel export, session list, low-stock and budget-threshold notifications; warehouse users see every warehouse (needs `UserWarehouses`).

## Decisions (confirmed by the user, 2026-12-05)
- Approval tiers: ≤ 50,000 direct manager; ≤ 250,000 + CFO; above + CEO. Editable via `/api/v1/approval-rules`.
- Ledger accounts 1100 (cash) / 2100 (payables) / 5100 (expense), configurable under `Finance` in appsettings.
- Invoice price tolerance 0 %; partial payments allowed.
- Phase-1 payment methods: Bank Transfer, Sandbox, External Transfer (external needs a transaction reference).
- Over-receipt is rejected.
- Single company in Phase 1 (company isolation is enforced and tested; no company-management screen).
- Docker: done 2026-12-05 (see R2).
- Playwright e2e: postponed (at most one journey test if time is left).
- Out-of-spec features: AI done as rule-based insights (decided 2026-12-05). Still undecided / not requested: Excel/PDF export, attachments, budget transfers, period close.
- Local `nuvanta` database was rebuilt again on 2026-12-05 from GROUP1–16 (earlier states are backups in the SQL Server Backup folder: `nuvanta_before_cleanup_20261205.bak`, `nuvanta_before_rebuild_20261205b.bak`). It holds the original seed plus ONE walkthrough run (`tests/smoke/walkthrough.py`: 52 audit rows, 19 with old and new values, balanced journal, no insight alerts). Do not run the smoke scripts again before the demo: every run adds budgets, invoices of 9,000 for the same supplier (which Insights flags as duplicates) and payments, and audit rows can no longer be deleted.

## Log
| Date | Task | Commit |
|---|---|---|
| 2026-12-04 | Audit + CLAUDE.md + STATUS.md | 07074ad |
| 2026-12-05 | P2.1 budgets create stray `;` | 0b94350 |
| 2026-12-05 | P1.1 + P1.2 auth by default, permissions | c8755ae |
| 2026-12-05 | P1.3 + P1.4 + P1.6 scope, JWT identity, no escalation | f1f454a |
| 2026-12-05 | P1.7 connection string removed | 8057e9e |
| 2026-12-05 | P2.5 audit writes | 3a233b0 |
| 2026-12-05 | P2.2 + P2.3 invoices, payments, ledger, cash | eee1738 |
| 2026-12-05 | P2.4 notifications | dcd3782 |
| 2026-12-05 | P2.6 approval chains + rules | 1e84d5e |
| 2026-12-05 | Concurrent payment creation closed + decisions recorded | 1487137 |
| 2026-12-05 | Rule-based insights: anomaly alerts + review, budget risk, cash forecast | (this commit) |
| 2026-12-05 | Docker stack run and verified; walkthrough can target another stack | 966163d |
| 2026-12-05 | Security review: self-registration off, /companies scoped, forwarded headers, data scope, password reset email | 201e0a8 … c3c4e03 |
| 2026-12-05 | db-init waits for the databases after a restart | 6cd9593 |
| 2026-12-05 | Review fixes: rank guard, cancel request/budget, lockout, PO unique index, diagnostics permission | e0d46c9 … ba10cdb |
| 2026-12-05 | CSP and no third-party scripts/fonts; database paging; db-init retry | 75a42c8 … 107bbcd |
| 2026-12-05 | Requirements check: audit old/new values, per-allocation figures, master data + Setup screen, security headers, Stage 8/9 documents | d2c6f09 … (this commit) |
