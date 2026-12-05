# Test plan and report (Stage 8)

Report date: 2026-12-05. Everything below was run, not estimated.

## 1. Layers and tools

| Layer | Tool | Where | What it covers |
|---|---|---|---|
| Backend unit | xUnit, in-memory unit of work | `tests/Nuvanta.UnitTests` (166 tests) | Services, validators, calculations, permission and scope decisions, the audit interceptor (EF in-memory) |
| API integration | `WebApplicationFactory`, EF in-memory | `tests/Nuvanta.IntegrationTests` (59 tests) | Real pipeline: routes, auth, filters, error contract, scope, the spec's end-to-end demonstration over HTTP |
| Frontend | Vitest + jsdom | `frontend/src/**/*.spec.ts` (68 tests) | Components, forms, guards, error and loading states |
| Real database | Python scripts against SQL Server | `tests/smoke/` | Full scenario, budget race, payment race, on SQL Server (local and Docker) |
| Docker stack | GitHub Actions job `docker-stack` | `.github/workflows/ci.yml` | Clean database (GROUP1..18), nginx, full scenario and both race checks |
| Security | Reflection test + manual | `EveryEndpointIsGuardedTests` and the checklist | Every endpoint without a token and without a permission |

Also run: ESLint (`npm run lint`, in CI) and 12 Playwright browser tests (`frontend/e2e`: sign-in and sign-out, forgot password, menus per role, phone menu, a request raised, attached, submitted and approved by another user; run in CI against the Docker stack, and locally 12 of 12 passed). Counts at this release: 187 unit + 62 integration + 76 Vitest. Not covered: the automatic integration tests use EF in-memory, which cannot check rowversion, unique indexes or transaction rollback, so those are checked by the SQL Server scripts above; GROUP17 / GROUP18 were applied by the Docker database build and exercised by the browser journey (attachment upload). use EF in-memory, which cannot check rowversion, unique indexes or transaction rollback, so those are checked by the SQL Server scripts above.

## 2. Results

| Check | Result |
|---|---|
| `dotnet build Nuvanta.slnx -c Release -warnaserror` | 0 warnings, 0 errors |
| Backend unit tests | 166 passed, 0 failed |
| Backend integration tests | 59 passed, 0 failed |
| Frontend tests | 68 passed, 0 failed |
| Frontend production build | passes; no inline script or style in `index.html`, no third-party host |
| **Pass rate** | 293 / 293 = 100 % (target 95 %) |
| **Line coverage, financial / workflow / permission logic** | 82.5 % (2235 / 2709 lines) (target 70 %) |
| Line coverage, whole Application layer (non-DTO) | 73.4 % |
| Requirements covered by tests | see `Requirements_Traceability.md`: 30 of 36 Must requirements fully done and tested, 6 partial |
| NuGet and npm vulnerability scan | 0 vulnerable packages (`dotnet list package --vulnerable`, `npm audit --omit=dev`) |

Coverage is measured with `dotnet test --collect:"XPlat Code Coverage"` over both test projects (a line counts as covered if either project runs it). The lowest files are `DepartmentService`, `SupplierService`, `InventoryService`, `AuthService` (45 %) and `LedgerService` (51 %); they are exercised mostly by the smoke scripts, not by unit tests.

### Real-database results (SQL Server Express and the Docker stack)

| Scenario | Result |
|---|---|
| Spec section 14 demonstration (`walkthrough.py`) | Passes locally and in Docker through nginx, same figures: spent 9,000, journal balanced, 16 audit rows |
| Budget race (`concurrency.py`) | Before the fix 15 / 15 rounds committed 80,000 on a 60,000 allocation; after, 0 / 15 |
| Payment creation race (`payment_race.py`) | Before the fix 8 / 8 rounds accepted two payments for one invoice; after, 0 / 8 (second gets 409) |
| Two purchase orders for one request at once | One 201, one 409 |
| Cancel an approved request | Commitment goes from 6,000 to 0; a second cancel changes nothing |
| 5 wrong passwords | 401 x4 then 423; the right password is refused while locked |
| `GET /health/database` | Administrator 200, CFO 403 |
| Audit log tamper test | UPDATE and DELETE on `dbo.AuditLogs` are refused by the trigger |
| Cold start of the Docker stack, three times in a row | `db-init` succeeds each time |
| 20 filtered list calls (database paging) | All 200 |
| Phone width (375 px) | Layout collapses to a menu button; tables scroll inside their frame; the page does not overflow |
| Response time | Slowest of 17 main read calls: 50 ms (targets: API under 2 s, dashboards under 3 s) |

## 3. Critical journeys (acceptance)

1. Finance Manager creates a budget and allocates it → CFO approves (the creator cannot) → Employee requests → manager / CFO approve by amount (the requester cannot approve their own) → Procurement orders → Warehouse receives (stock rises by movement) → Accountant registers and validates the invoice → payment recorded → another user confirms it once → budget, invoice, cash and ledger update together → dashboards and audit show it. Test: `EndToEndWorkflowTests` (HTTP), `walkthrough.py` (SQL Server, Docker).
2. Authorization: no token, no permission, another company, another department, own record only. Tests: `EveryEndpointIsGuardedTests`, `AuthorizationTests`, `CompaniesScopeTests`, `DataScopeApiTests`.
3. Failure and retry: failed payment stays unpaid; duplicate confirmation settles once; refresh-token reuse revokes the family; lockout. Tests: `FinanceTests`, `LoginLockoutTests`, `payment_race.py`.

## 4. How to run

```powershell
dotnet test Nuvanta.slnx                                   # backend, 225 tests
npm --prefix frontend test -- --watch=false                # frontend, 68 tests
# against a running API (local or Docker):
$env:NUVANTA_BASE="http://localhost:8080/api/v1"; $env:NUVANTA_PASSWORD="<seed password>"
python -I tests/smoke/walkthrough.py                       # then, a minute apart (login limit): concurrency.py, payment_race.py
```

Test data is synthetic. The smoke scripts create budgets, orders, invoices and payments on every run (including 9,000 invoices that Insights flags as duplicates), so run them on a throw-away database.
