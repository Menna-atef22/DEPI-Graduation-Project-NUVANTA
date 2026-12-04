# NUVANTA — Project Status

Last audit: 2026-12-04, against `main` at commit `15c1169`.
Build: `dotnet build Nuvanta.slnx` → 0 errors, 15 warnings. Tests: 9/9 passing.

How to use this file: the user picks the next task; implement it, show the diff, get approval,
commit (one commit per task), push to `main`, then tick the task here (`[x]`) with the commit hash.

> The authz plan in `Documents/temp/WhatsApp Image … 4.07.54 PM.jpeg` names its work packages as
> `feature/...` branches. **We no longer create branches** — treat those names as task names only.

---

## ✅ Done

**Database & Domain**
- 41 entities + 41 Fluent API configurations, `GenericRepository<T>`, `UnitOfWork` with transactions.
- SQL scripts GROUP1–10 (GROUP9 = refresh/reset tokens, GROUP10 = hierarchy, roles, permissions, seed users, `ManagerUserID`).

**Authentication (Person 1)** — all 8 endpoints at `/api/auth/*` and `/api/v1/auth/*`:
register, login (rate-limited), refresh (rotation + reuse detection), logout, forgot-password,
reset-password, change-password, me. JWT with the agreed claims; `ICurrentUserService`.

**Core APIs — endpoints present**

| Module | Endpoints |
|---|---|
| 1. Departments & cost centers | 6 / 6 |
| 2. Budgets | 10 / 10 (create is broken — task P2.1) |
| 3. Purchase requests + approvals inbox | 9 / 9 |
| 4. Suppliers & purchase orders | 9 / 9 |
| 5. Goods receipt & inventory | 6 / 6 |
| 8. Dashboard & audit logs (read) | 5 / 7 (notifications missing) |

**Authorization (Person 2) — from the 13-step plan**
- #1 authz-seed-hierarchy ✅ (GROUP10 SQL)
- #5 users CRUD, #6 roles & permissions, #7 user assignments (roles/manager/activate/deactivate),
  #8 hierarchy tree — endpoints exist, but **none are protected** (see P1).

**Frontend (Angular)**
- Login page (UI only), dashboard (mock data), main layout, sidebar, header, ~10 shared components.

---

## ❌ To do — by priority

### 🔴 P1 — Security (blocker: everything else depends on it)
- [ ] **P1.1** Protect all business endpoints. Today only `AuthController` has `[Authorize]`;
      anyone can create users, assign roles and approve budgets without logging in.
      Add a fallback policy requiring authentication; keep `[AllowAnonymous]` only on public auth + health.
- [ ] **P1.2** Permission requirement + handler + policies (authz plan #2). Map permissions from GROUP10 seed.
- [ ] **P1.3** `IUserScopeService` — company / department / own / warehouse scope (authz plan #3).
- [ ] **P1.4** Take the actor from the JWT, not the client. Remove `companyId` / `userId` query params
      and `UserId` / `UserID` from request DTOs (`ApproveBudgetDto`, `RejectBudgetDto`,
      `Submit/Approve/Reject/ReturnPurchaseRequestDto`, `CreatePurchaseRequestDto`, PO DTOs, inbox `userId`, …).
      Right now Maker–Checker can be bypassed by sending another user's ID.
- [ ] **P1.5** Protect purchase requests end-to-end as the reference module (authz plan #4), then each module (#11).
- [ ] **P1.6** Prevent privilege escalation on role/permission assignment; verify in `UserManagementService` / `RoleManagementService`.
- [ ] **P1.7** Move the connection string out of `backend/Nuvanta.API/appsettings.json` (teammate's local server) to user-secrets.

### 🟠 P2 — Bugs and missing core modules
- [x] **P2.1** (0b94350) Bug: stray `;` after the `if` in `BudgetsController.create` makes `POST /api/v1/budgets` always return 400.
      Fix (verified to build and pass tests on 2026-12-04, not yet committed — user asked not to change code during setup):
      ```diff
      - if (!await _budgetServices.PeriodExistsAsync(dto.CompanyID, dto.FinancialPeriodID, ct)) ;
      - return BadRequest("FinancialPeriodId does not exist for this company");
      + if (!await _budgetServices.PeriodExistsAsync(dto.CompanyID, dto.FinancialPeriodID, ct))
      +     return BadRequest("FinancialPeriodId does not exist for this company");
      ```
- [ ] **P2.2** Module 6 — Supplier invoices & payments: 0 / 9 endpoints. Needs PO/receipt/invoice matching,
      Pending → Confirmed/Failed, idempotent confirmation, atomic invoice + budget + ledger update.
- [ ] **P2.3** Module 7 — Cash transactions & ledger: 0 / 6 endpoints. Balanced journal entries, source reference, immutability, reversal.
      Chart of accounts / posting rules must be confirmed with the team before coding.
- [ ] **P2.4** Module 8 — Notifications: 2 endpoints missing and **no notifications table** in the DB (needs a new SQL script GROUP11).
- [ ] **P2.5** Audit log writes: only reads exist; no action writes an audit row.
- [ ] **P2.6** Approval rules endpoints + amount-based routing (authz plan #9) and atomic Maker–Checker approvals (#10).

### 🟡 P3 — API quality
- [ ] **P3.1** FluentValidation (validators in `Nuvanta.Application/Validators`, one action filter, `ValidationProblemDetails`).
- [ ] **P3.2** Bearer token support in Swagger/OpenAPI (authz plan #12).
- [ ] **P3.3** Cleanup: three unused `Class1.cs`; unify routes (`api/companies`, `api/health` → `api/v1/...`); fix the 15 build warnings.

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

## Decisions still open (confirm with the team before coding)
- Approval thresholds and approval chain per amount.
- Chart of accounts and journal posting rules.
- Partial receipts / over-receipt / partial payments / invoice tolerances.
- Single-company assumption for Phase 1.

## Log
| Date | Task | Commit |
|---|---|---|
| 2026-12-04 | Audit + CLAUDE.md + STATUS.md | 07074ad |
| 2026-12-05 | P2.1 budgets create stray `;` | 0b94350 |
