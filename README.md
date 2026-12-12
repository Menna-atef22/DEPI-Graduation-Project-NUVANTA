# NUVANTA

AI-powered enterprise financial & operations management system (ERP-style), built as a DEPI graduation project
(Full-Stack .NET Web track).

**Stack:** ASP.NET Core Web API (.NET 10, EF Core 10, SQL Server) · Angular 22 (standalone components, Tailwind CSS 4, Chart.js) ·
xUnit + `WebApplicationFactory` (backend tests) · Vitest (frontend tests).

> Project idea, problem, goals and features (PDF): [`Documents/NUVANTA_Project_Documentation.pdf`](Documents/NUVANTA_Project_Documentation.pdf).
> Presentation (18 slides, speaker notes included): [`Documents/NUVANTA_Presentation.pptx`](Documents/NUVANTA_Presentation.pptx).
> API reference: [`Documents/API_Documentation.md`](Documents/API_Documentation.md) (136 endpoints, permissions, error codes).
> Live task list and open decisions: [`Documents/STATUS.md`](Documents/STATUS.md). Rules for working in this repo: [`CLAUDE.md`](CLAUDE.md).

## What it does

Budgets → purchase requests with an amount-based approval chain → purchase orders → goods receipt and inventory →
supplier invoices (3-way matching) → payments → general ledger and cash, with role-based dashboards, financial reports with CSV export, notifications and an
audit trail. Everything is enforced on the server: permission **and** company/department scope on every endpoint,
maker–checker on approvals, idempotent payments, balanced and immutable ledger entries.

## Repository layout

```
backend/    Nuvanta.Domain · Nuvanta.Application · Nuvanta.Infrastructure · Nuvanta.API   (layered, dependencies point inward)
frontend/   Angular app (core/ auth + typed API, features/ pages, shared/ components, layout/)
database/   SQL scripts NUVANTA_GROUP1..20_SQLSERVER.sql  (database-first, run in order)
tests/      Nuvanta.UnitTests · Nuvanta.IntegrationTests
Documents/  specifications, design documents and STATUS.md
```

Where the sign-in code is: an `Authentication/` folder in each backend layer (`backend/Nuvanta.*/Authentication/`) and `frontend/src/app/core/auth` + `features/auth`; permission checks are in `backend/Nuvanta.API/Authorization/`.

## Deliverables

| Required | Where |
|---|---|
| Source code (frontend and backend) | [`backend/`](backend), [`frontend/`](frontend), [`tests/`](tests) |
| Database files and ERD | [`database/`](database) (20 SQL scripts), [`Documents/Database/`](Documents/Database) (ERD and schema) |
| Project documentation (PDF) | [`Documents/NUVANTA_Project_Documentation.pdf`](Documents/NUVANTA_Project_Documentation.pdf) |
| API documentation | [`Documents/API_Documentation.md`](Documents/API_Documentation.md) |
| README | this file |
| Presentation | [`Documents/NUVANTA_Presentation.pptx`](Documents/NUVANTA_Presentation.pptx) and the one-slide [`NUVANTA_Overview_Slide.png`](Documents/NUVANTA_Overview_Slide.png) |
| Also | [`Demo_Script.md`](Documents/Demo_Script.md), [`Discussion_QA.md`](Documents/Discussion_QA.md), requirements, design, test plan, security checklist and deployment guide in [`Documents/`](Documents) |

## Requirements

- .NET 10 SDK
- SQL Server (Express is fine)
- Node.js **22.22.3 or newer** (the Angular 22 CLI refuses older versions)

## First-time setup

1. **Database.** Run the scripts in `database/` in numeric order, `GROUP1` → `GROUP20` (SSMS, or `sqlcmd -S .\SQLEXPRESS -E -C -I -b -i <file>`; the `-I` flag is required). GROUP1 creates the
   `nuvanta` database. GROUP10 seeds the role hierarchy, permissions and demo users; GROUP11 adds finance constraints and the
   notifications table; GROUP12 adds the approval chains (its thresholds are a proposal, see STATUS.md); GROUP13 adds the `rowversion` columns that stop two simultaneous approvals or payments from overspending (race conditions); GROUP14 adds the table that stores anomaly-alert reviews; GROUP15 adds login lockout columns, the one-active-order-per-request index and the `System.Health` permission; GROUP16 makes the audit log tamper-proof; GROUP17 renames payment status Completed to Paid; GROUP18 adds the attachment tables; GROUP19 converts the currency from SAR to EGP; GROUP20 adds opening cash to budgets.
2. **Secrets** (the API refuses to start without the first two):

   ```bash
   dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost\SQLEXPRESS;Database=nuvanta;Trusted_Connection=True;TrustServerCertificate=True;" --project backend/Nuvanta.API
   dotnet user-secrets set "Jwt:Key" "<at least 32 random characters>" --project backend/Nuvanta.API
   dotnet user-secrets set "Auth:DevSeedPassword" "<password for the seeded demo users>" --project backend/Nuvanta.API
   ```

   The seeded users (for example `cfo@advancedtech.com`, `accountant@advancedtech.com`) carry a placeholder hash. In the
   **Development** environment they accept `Auth:DevSeedPassword` and are re-hashed on first login. Never commit secrets.

## Run

```bash
dotnet run --project backend/Nuvanta.API --launch-profile https   # https://localhost:7197, Swagger at /swagger
npm --prefix frontend ci
npm --prefix frontend start                                       # http://localhost:4200 (proxies /api to the API)
```

In Swagger use **Authorize** and paste the access token returned by `POST /api/v1/auth/login`.

## Test and build

```bash
dotnet build Nuvanta.slnx
dotnet test Nuvanta.slnx                  # unit tests + HTTP integration tests (in-memory database)
npm --prefix frontend test -- --watch=false
npm --prefix frontend run build
```

The integration tests host the real API in memory and drive the spec's end-to-end demonstration (budget → request → approval →
PO → receipt → invoice → payment → ledger → audit) with a different person at each control point, plus 401/403/scope checks.
They use an in-memory database, so SQL-Server specifics (triggers, computed columns, real transactions) are not exercised by them.

With the API running against a seeded database, `python -I tests/smoke/walkthrough.py` repeats the same demonstration against real SQL Server
with the seeded users.

`python -I tests/smoke/concurrency.py` fires two approvals at the same instant against one allocation: exactly one must win and the other get `409`.

CI (`.github/workflows/ci.yml`) runs the same build and tests on every push and pull request, and fails on committed secrets.

## Docker

```bash
cp .env.example .env        # then edit the passwords and the JWT key
docker compose up --build   # http://localhost:8080
```

Compose starts SQL Server, runs every script in `database/` (`database/docker-init.sh`), the API and an nginx container that
serves the Angular build and forwards `/api` to the API.

Tested on 2026-12-05 (Docker Engine 29 + Compose v5 inside WSL2 on Windows): all images build, `db-init` applies every script in `database/`, the stack comes up and
`tests/smoke/walkthrough.py` passes against it with identical numbers to a local run
(`NUVANTA_BASE=http://localhost:8080/api/v1 NUVANTA_PASSWORD=<AUTH_DEV_SEED_PASSWORD> python -I tests/smoke/walkthrough.py`, which needs
`ASPNETCORE_ENVIRONMENT=Development`). With `Production` (the default) Swagger is not mapped and the seeded demo logins are refused.

Email (password reset): nothing to configure. Every message lands in the Mailpit inbox that `docker compose` starts (http://localhost:8025, free, local).
To ALSO reach real inboxes (free): fill the five `MAIL_RELAY_*` lines in `.env` with a Gmail address and an App password (steps in `.env.example`). Only real addresses are
relayed; the seeded `@advancedtech.com` users stay on the machine. The link in the email opens on the address the user came from (localhost, or a LAN address in Development),
and falls back to `APP_PUBLIC_BASE_URL` for anything not trusted. Share the relay lines with teammates privately; `.env` is never committed. Without Docker, set `Email:*` / `Email:Relay*`
(user-secrets) and `Forgot your password?` also returns the token in Development. Self-registration (`Auth__AllowSelfRegistration`) is off by default.

Notes:
- Keep `database/docker-init.sh` and the Dockerfiles on LF line endings (`.gitattributes` does it for a git checkout). With CRLF the init
  container dies with `set: Illegal option -`.
- Docker Engine inside WSL stops when no WSL session is open, which also stops the containers. Keep a terminal open with
  `wsl -d <distro> -e sleep infinity`, or use Docker Desktop.

## Security model in one minute

- Every endpoint requires a signed-in user unless it is explicitly public (login/refresh/forgot-password and `GET /api/health`).
- `[HasPermission("Budget.Approve")]` on each action checks the JWT `permission` claims; the names come from the permission
  catalogue seeded by GROUP10.
- `userId` and `companyId` are read from the token only. Records of another company answer `404`.
- The user who creates a financial item can never approve it (`MAKER_CANNOT_APPROVE`). A role cannot be given permissions or a
  level above the person assigning it.
- Errors are `application/problem+json` with `code` and `traceId`; validation errors list the fields.
- Hiding a menu entry in Angular is only a convenience: the API decides.

## Production notes

Provide `ConnectionStrings__DefaultConnection` and `Jwt__Key` (and `Cors__AllowedOrigins__0` when the UI is on another origin) as
environment variables or a secret manager. Swagger and the seeded dev logins exist only in the Development environment. Use a
database login with least privilege, back up before applying SQL scripts and keep HTTPS in front of the API.
