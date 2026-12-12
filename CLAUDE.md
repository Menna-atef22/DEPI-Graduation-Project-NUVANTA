# NUVANTA — Instructions for Claude Code

NUVANTA is an AI-powered enterprise financial & operations management system (ERP-style),
built as a DEPI graduation project (Full-Stack .NET Web track, instructor Ahmed Mohamed Maher).
Team: Menna Atef (team lead, repo owner), Nour Hany, Weam Emad, Nourhan Fawzy, Omar Mohamed.

**Start every session by reading `Documents/STATUS.md`** — it is the live list of what is done,
what is missing, and what to do next. Keep it updated as tasks finish.

---

## 1. How to work with the user (agreed rules — follow strictly)

- **Language:** talk to the user in natural Egyptian colloquial Arabic. Keep code, file names,
  commands and technical terms in English. Put code, paths and commands in code blocks or inline
  code, on their own lines when mixed with Arabic, so RTL/LTR stays readable.
- **Explain the "why"**, not just the "what", and give short step-by-step breakdowns.
- **The user does not like the terminal.** Run all commands yourself (build, test, git, npm).
  Never hand the user terminal steps to run unless something truly needs them (e.g. a secret only
  they know, or an approval on their machine).
- **Claude leads the project** (user's decision, 2026-12-05): pick the next task from `Documents/STATUS.md`, implement it,
  run build + tests, commit with your own message and push to `main` without waiting for per-task approval.
  Report what changed afterwards. Still ask the user for decisions that are really theirs: business rules,
  real credentials/secrets, and downloading or installing tools.
- **One commit per task**, so any task can be reverted on its own.
- **Push directly to `main`.** Do NOT create new branches (the user decided this).
  Each file goes in its proper place in the existing structure.
- **Commit message format:** `type(scope): summary` — types: `feat, fix, docs, test, refactor, chore`.
  Example: `fix(budgets): remove stray semicolon that made create always return 400`.
- Before every commit: `dotnet build Nuvanta.slnx` and `dotnet test Nuvanta.slnx` must pass
  (and `npm run build` for frontend changes). Report the result to the user.
- After a task is approved and pushed, update `Documents/STATUS.md` in the same or a follow-up `docs` commit.
- Never commit secrets, connection strings, JWT keys or API keys. Use `dotnet user-secrets`.

---

## 2. Tech stack (the real one — some docs are outdated)

| Layer | Stack |
|---|---|
| Backend | ASP.NET Core Web API, **.NET 10** (`net10.0`), EF Core 10, SQL Server |
| Frontend | **Angular 22** (standalone components), TypeScript, Tailwind CSS 4, Chart.js 4, RxJS |
| Tests | xUnit + coverlet (backend), Vitest + jsdom (frontend) |
| Database | **Database-first**: SQL scripts in `database/`, no EF migrations folder |

> ⚠️ The Stage 6/8/9 guides and the Planning doc say **React/Vite**. The project is **Angular**.
> Always build the frontend in Angular. Apply the guides' ideas, not their React specifics.

---

## 3. Repository structure

```
Nuvanta.slnx                     solution (backend + tests)
backend/
  Nuvanta.Domain/                entities (46), IGenericRepository<T>, IUnitOfWork
  Nuvanta.Application/           DTOs, service interfaces (Interfaces/), services (Services/), Result/GenericResult<T>
  Nuvanta.Infrastructure/        NuvantaDbContext, one Fluent API configuration per entity, repositories, JWT/CurrentUser services
  Nuvanta.API/                   controllers, middleware, Program.cs, Extensions/
frontend/                        Angular app (features/, shared/components/, layout/, core/services/)
database/                        SQL scripts NUVANTA_GROUP1..20_SQLSERVER.sql (run in order 1→20; all idempotent from GROUP9 on)
tests/                           Nuvanta.UnitTests, Nuvanta.IntegrationTests
Documents/                       all project documents (see section 6)
```

Authentication lives in an `Authentication/` folder inside each layer (Domain: refresh and reset tokens; Application: `AuthService`, DTOs, `IJwtTokenService`;
Infrastructure: `JwtTokenService`, token mappings; API: `AuthController`, JWT setup; frontend: `core/auth` and `features/auth`). Authorization sits beside it in `Nuvanta.API/Authorization/`.

Architecture: layered modular monolith. Dependencies point inward only:
API → Application → Domain, and API → Infrastructure → Application/Domain.
- Business rules live in **Application services**, never in controllers.
- Services return `Result` / `GenericResult<T>` with stable error codes
  (`NOT_FOUND`, `FORBIDDEN`, `MAKER_CANNOT_APPROVE`, `INVALID_STATE`, …); controllers map them to HTTP codes.
- Multi-record financial operations go through `IUnitOfWork.ExecuteInTransactionAsync`.
- EF mapping: one `<Entity>Configuration` per entity with Fluent API; no data annotations.
  Preserve existing DB table/column names — never rename columns to match examples in docs.

---

## 4. Build, run, test

```bash
dotnet build Nuvanta.slnx
dotnet test Nuvanta.slnx
dotnet run --project backend/Nuvanta.API --launch-profile https   # API: https://localhost:7197, Swagger at /swagger
npm --prefix frontend ci
npm --prefix frontend start                                       # http://localhost:4200
npm --prefix frontend run build
```

Required local secrets (the API refuses to start without them):

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "<connection string>" --project backend/Nuvanta.API
dotnet user-secrets set "Jwt:Key" "<at least 32 chars>" --project backend/Nuvanta.API
dotnet user-secrets set "Auth:DevSeedPassword" "<dev password>" --project backend/Nuvanta.API   # optional, for seeded users
```

`appsettings.json` holds no secrets (connection string, JWT key, SMTP password all come from user-secrets or environment variables).
Optional: `Email:Host` / `Email:Password` for the password-reset email, `Auth:AllowSelfRegistration` (off by default),
`Auth:MaxFailedAttempts` / `Auth:LockoutMinutes` (5 / 15), `ForwardedHeaders:Enabled` (on in docker-compose behind nginx).

---

## 5. Domain rules that must never be broken

- **Server-side authorization on every endpoint.** Hiding a button in the UI is not security.
- **Never trust client-supplied identity.** `UserId`, `CompanyId`, `DepartmentId` come from the JWT
  via `ICurrentUserService` — not from the query string or request body.
- **Data scope:** a user only sees records in their scope (company / department / own / assigned warehouse). Enforced through `IDataScopeService`; the per-module rules are in `Documents/DataScope_Matrix.md`.
  Company A must never read Company B's data even if it knows the ID.
- **Maker–Checker:** whoever creates/submits a financial request can never approve it →
  HTTP 403 with code `MAKER_CANNOT_APPROVE`.
- **No privilege escalation:** a user cannot grant a role or permission higher than their own.
- **Money is `decimal`**, never float/double.
- **Budget:** allocations never exceed the parent budget; commitment reserved exactly once on approval,
  released exactly once on reject/cancel.
- **Payments:** confirmation is idempotent (no duplicate settlement or journal entry); a failed payment stays unpaid.
- **Ledger:** debits = credits; posted entries are immutable — correct with reversal entries only.
- **Inventory:** stock changes only through `StockMovement` records, atomically with the balance update.
- **Audit:** sensitive actions write an audit row (actor, timestamp, entity, action) — never secrets.
- Errors are ProblemDetails (`application/problem+json`) with `code` and `traceId`; no stack traces outside Development.
- API routes: `/api/v1/<plural-resource>`, camelCase JSON, pagination `page`/`pageSize` returning `totalCount` + `items`.

### Role hierarchy (seeded by `database/NUVANTA_GROUP10_AUTHZ_HIERARCHY_SQLSERVER.sql`)

| Level | Role | Reports to | Department |
|---|---|---|---|
| L0 | Platform Administrator | outside the chain (technical only) | IT & Ops |
| L1 | CEO | — | Executive Office |
| L2 | CFO | CEO | Finance |
| L2 | Operations Director | CEO | Executive Office |
| L2 | Internal Audit Manager | CEO (independent) | Executive Office |
| L3 | Finance Manager | CFO | Finance |
| L3 | Procurement Manager (Dept Manager) | Operations Director | Procurement |
| L3 | Warehouse Manager (Dept Manager) | Operations Director | Warehouse |
| L3 | IT Manager (Dept Manager) | Operations Director | IT & Ops |
| L4 | Accountant | Finance Manager | Finance |
| L4 | Procurement Officer | Procurement Manager | Procurement |
| L4 | Warehouse Officer | Warehouse Manager | Warehouse |
| L4 | Auditor (read-only) | Internal Audit Manager | Executive Office |
| L5 | Employee / Requester | their department manager | IT & Ops |

JWT claims contract (from `Documents/NUVANTA_Auth_Person1_Handover.md`): `sub`/`uid` (UserID), `email`,
`company_id`, `branch_id`, `department_id`, one `ClaimTypes.Role` per role, one `permission` claim per permission.

---

## 6. Project documents (source of truth for requirements)

| File | Use it for |
|---|---|
| `Documents/STATUS.md` | **Live task list — read first** |
| `Documents/DataScope_Matrix.md` | Who sees which records inside a company (Own / Department / Company / All) |
| `Documents/Requirements_Traceability.md` | The 60 requirements: done / partial / not built, and where each is tested |
| `Documents/Test_Plan_and_Report.md`, `Security_Checklist.md`, `Defect_Register.md` | Stage 8 deliverables (results, checklist, defects) |
| `Documents/Deployment_Guide.md`, `Release_Notes.md` | Stage 9 deliverables (deploy, backup / restore, rollback, handover, release notes, smoke report) |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Core_Backend_APIs_Detailed_Implementation_Specification.docx` | Endpoints and business rules for the 8 core modules |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Authorization_Hierarchy_Person2 (1).docx` | Authorization: permission matrix, data scope, policies |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Person1_Authentication_Implementation_Guide.docx` | Authentication guide (already implemented) |
| `Documents/NUVANTA_Auth_Person1_Handover.md` | Auth handover: claims, endpoints, `ICurrentUserService` |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Stage_6_AI_Chatbot_Implementation_Guide.docx` | AI in-app help chatbot (reduced scope) |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Stage_8_Testing_and_Security_Implementation_Guide.docx` | Testing & security checklist |
| `D:\NUVANTA\Instructor_Specs\NUVANTA_Stage_9_Deployment_and_Final_Release_Guide.docx` | Deployment & release |
| `D:\NUVANTA\Instructor_Specs\WhatsApp Image … 4.07.54 PM*.jpeg` | Authz branch plan (13 work packages) and the role hierarchy table above |
| `D:\NUVANTA\Instructor_Specs\WhatsApp Image … 10.58.40 AM.jpeg` | Endpoint count / difficulty per core module |
| `Documents/NUVANTA_Implementation.pdf` | Implementation snapshot (30 Nov — partly outdated: auth now exists) |
| `Documents/NUVANTA_System_Design.pdf`, `NUVANTA_Requirements_Gathering.pdf` | Architecture and numbered requirements (FR-…) |
| `Documents/Database/*.pdf` | ERD and schema |

The instructor's reference files (the `.docx` guides and the WhatsApp images) are no longer in the repository: they live in `D:\NUVANTA\Instructor_Specs\` and in the git history before the commit that removed `Documents/temp/`.
`.docx` files can be read with `pandoc "<file>" -t plain` (or by extracting `word/document.xml`).
