# NUVANTA — Project Status

Last updated: 2026-12-05, `main` at `1e84d5e`.
Build: `dotnet build Nuvanta.slnx` → 0 errors. Tests: 43/43 passing (unit only; nothing has been run against a real SQL Server yet).

How to use this file: the user picks the next task; implement it, show the diff, get approval,
commit (one commit per task), push to `main`, then tick the task here (`[x]`) with the commit hash.

> The authz plan in `Documents/temp/WhatsApp Image … 4.07.54 PM.jpeg` names its work packages as
> `feature/...` branches. **We no longer create branches** — treat those names as task names only.

---

## ✅ Done

**Database & Domain**
- 44 entities + Fluent API configurations (41 original + `RefreshToken`, `PasswordResetToken`, `Notification`, `ApprovalRuleStep`), `GenericRepository<T>`, `UnitOfWork` with transactions.
- SQL scripts GROUP1–12. **GROUP11** (finance unique indexes + `Notifications`) and **GROUP12** (`ApprovalRuleSteps` + proposed approval tiers) **must be run on every database** before the new endpoints work.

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

**Tests:** 48 unit tests (permissions, scope, escalation, audit, finance, ledger, notifications, approval chain).

**Frontend (Angular):** login page (UI only), dashboard (mock data), main layout, sidebar, header, ~10 shared components.

---

## ❌ To do — by priority

### 🟠 P2 — all done (see Done above)
- [x] **P2.1** (0b94350) `BudgetsController.create` stray `;` fixed.

### 🟡 P3 — all done (see Done above)

### 🔵 P4 — Frontend (Angular)
- [ ] **P4.1** `provideHttpClient`, environment API base URL, typed API services (replace `core/services/mock-data.ts`).
- [ ] **P4.2** Auth service, JWT interceptor (with refresh), route guard, real login/logout.
- [ ] **P4.3** Module pages — all are 9-line stubs today: budget, purchase requests, approvals, suppliers,
      inventory, invoices, payments, users, settings.
- [ ] **P4.4** Role-based navigation and dashboards.

### 🟣 P5 — Stages 6, 8, 9
- [ ] **P5.1** Stage 6 — in-app help chatbot: `POST /api/chat/messages`, `IChatAssistantService` + provider adapter
      (mock if no provider approved), curated FAQ, Angular chat panel. No business actions, no DB access.
- [ ] **P5.2** Stage 8 — tests: authorization (401/403/scope), Maker–Checker, budget, payments, ledger, inventory;
      integration tests with `WebApplicationFactory`. Today: 9 tests, 2 are placeholders.
- [ ] **P5.3** Stage 9 — CI (`.github/workflows/ci.yml`), Dockerfile(s) + Docker Compose, full README, deployment guide.

---

## Decisions still open (the code runs on a PROPOSAL; confirm with the team)
- Approval tiers are proposed in GROUP12: ≤ 50,000 direct manager; ≤ 250,000 + CFO; above + CEO. Change via `/api/v1/approval-rules`.
- Ledger posting uses accounts 1100 / 2100 / 5100 (configurable under `Finance` in appsettings): invoice Dr expense / Cr payables, payment Dr payables / Cr cash.
- Invoice price tolerance defaults to 0 %; partial payments are allowed.
- Phase-1 payment methods: Bank Transfer, Sandbox, External Transfer (external needs a transaction reference).
- Partial receipts / over-receipt rules (currently: over-receipt rejected).
- Single-company assumption for Phase 1.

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
