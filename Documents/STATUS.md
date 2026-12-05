# NUVANTA — Project Status

Last updated: 2026-12-05.
Build: `dotnet build Nuvanta.slnx` → 0 errors, 0 warnings. Tests: 84 unit + 37 HTTP integration (backend), 45 Vitest (frontend), all passing.
GROUP1–13 and the whole demonstration have been run against a real SQL Server Express (`tests/smoke/walkthrough.py` passes, UI checked against it); the first run found and fixed a computed-column/OUTPUT bug. The automated integration tests still use an in-memory database, and the Docker files have never been run.

How to use this file: pick the next task, implement it, run build + tests, commit (one commit per task), push to `main`,
then record it here with the commit hash. Claude leads and does the git steps itself (user's decision, 2026-12-05; see CLAUDE.md).

> The authz plan in `Documents/temp/WhatsApp Image … 4.07.54 PM.jpeg` names its work packages as
> `feature/...` branches. **We no longer create branches** — treat those names as task names only.

---

## ✅ Done

**Database & Domain**
- 44 entities + Fluent API configurations (41 original + `RefreshToken`, `PasswordResetToken`, `Notification`, `ApprovalRuleStep`), `GenericRepository<T>`, `UnitOfWork` with transactions.
- SQL scripts GROUP1–13. **GROUP11** (finance unique indexes + `Notifications`), **GROUP12** (`ApprovalRuleSteps` + proposed approval tiers) and **GROUP13** (`rowversion` columns) **must be run on every database** before the new endpoints work.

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

**Concurrency (race conditions)** — optimistic locking with `rowversion` on `Budgets`, `BudgetAllocations` and `SupplierInvoices` (GROUP13). Reserving budget touches the allocation, so two approvals on the same allocation collide: one wins, the other gets `409 CONCURRENCY_CONFLICT`. `tests/smoke/concurrency.py` reproduced the overspend before the fix (15/15 rounds committed 80,000 on a 60,000 allocation) and shows 0/15 after. Creating a payment touches the invoice too, so two payments created at the same instant for one invoice collide the same way (`tests/smoke/payment_race.py`: 8/8 rounds accepted both before the fix, 0/8 after; the loser gets `409 CONCURRENCY_CONFLICT`).

**Stage 6 chatbot** — `POST /api/chat/messages`: answers only from a curated, versioned knowledge base (no AI provider is approved; the interface is ready for one), refuses actions/data/SQL/prompt-injection, per-user rate limit, message text not audited. See `Documents/Chatbot_User_Guide.md`.

**Stage 8/9** — HTTP integration tests, GitHub Actions CI (`.github/workflows/ci.yml`), Dockerfiles + `docker-compose.yml` (never run), README with setup.

---

## ❌ To do — by priority

### 🟠 P2 — all done (see Done above)
- [x] **P2.1** (0b94350) `BudgetsController.create` stray `;` fixed.

### 🟡 P3 — all done (see Done above)

### Remaining work (nothing here blocks the core flow)
- [ ] **R2 Docker.** Run `docker compose up --build` once and fix whatever it shows (the SQL Server walk-through itself is done).
- [ ] **R4 Not built (not in the core spec):** Excel/PDF export (reports export CSV), attachments, budget transfers, period close, AI forecasting and anomaly review (`AI.*` permissions).
- [ ] **R5 Frontend e2e** (Playwright): postponed by decision.

---

## Decisions (confirmed by the user, 2026-12-05)
- Approval tiers: ≤ 50,000 direct manager; ≤ 250,000 + CFO; above + CEO. Editable via `/api/v1/approval-rules`.
- Ledger accounts 1100 (cash) / 2100 (payables) / 5100 (expense), configurable under `Finance` in appsettings.
- Invoice price tolerance 0 %; partial payments allowed.
- Phase-1 payment methods: Bank Transfer, Sandbox, External Transfer (external needs a transaction reference).
- Over-receipt is rejected.
- Single company in Phase 1 (company isolation is enforced and tested; no company-management screen).
- Docker: install and run `docker compose up --build` at the end of the project (needs the user's OK to install).
- Playwright e2e: postponed (at most one journey test if time is left).
- Still to discuss: out-of-spec features (Excel/PDF export, attachments, budget transfers, period close, AI).
- Pending reminder: clean the test data out of the local `nuvanta` database.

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
| 2026-12-05 | Concurrent payment creation closed + decisions recorded | (this commit) |
