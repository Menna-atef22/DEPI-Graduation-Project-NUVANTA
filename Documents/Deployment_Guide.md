# Deployment guide, rollback plan and operations handover (Stage 9)

## 1. What is deployed

| Part | Artifact | Notes |
|---|---|---|
| Database | SQL Server, scripts `database/NUVANTA_GROUP1..20_SQLSERVER.sql` | Run in numeric order with `sqlcmd -I -b`. GROUP1 creates the database; GROUP9 onward are idempotent (safe to run again) |
| API | `backend/Dockerfile` (image) or `dotnet publish -c Release` | Listens on 8080 inside the container |
| Web | `frontend/Dockerfile`: Angular build served by nginx, which also forwards `/api` to the API | One origin, so no CORS needed |
| Everything together | `docker-compose.yml` | `docker compose up --build -d` (database, schema job, API, web) |

## 2. Environments

| Environment | Database | Secrets | Notes |
|---|---|---|---|
| Local development | Local SQL Server | `dotnet user-secrets` | `ASPNETCORE_ENVIRONMENT=Development`: Swagger on, seeded demo logins accept `Auth:DevSeedPassword` |
| Staging | Separate database, synthetic data | Separate secrets | Same images as production; run the smoke tests below |
| Production | Dedicated database and login | Environment variables / secret manager | `ASPNETCORE_ENVIRONMENT=Production`: no Swagger, no seeded logins, HSTS, no-store API answers |

### Production configuration (never commit real values)

```
ASPNETCORE_ENVIRONMENT=Production
ConnectionStrings__DefaultConnection=<production secret>        # a login with data read/write only; the application never changes the schema
Jwt__Key=<at least 32 random characters, from the secret store>
Jwt__Issuer=Nuvanta.API            Jwt__Audience=Nuvanta.Client
Cors__AllowedOrigins__0=https://<your approved site>             # only needed if the site is on another origin than the API
App__PublicBaseUrl=https://<your site>                           # used in the password-reset link
# Docker compose runs Mailpit (local inbox http://localhost:8025) as Email__Host. Real addresses are also sent through Email__Relay* (RelayHost, RelayPort, RelayUseSsl, RelayUser, RelayPassword, RelayFromAddress), e.g. Gmail smtp.gmail.com:587 + App password. In production without Mailpit set Email__Host to your own SMTP server.
Email__Host=<smtp host>  Email__Port=587  Email__User=<user>  Email__Password=<secret>  Email__FromAddress=<sender>
ForwardedHeaders__Enabled=true                                   # only when the API is reachable only through your reverse proxy
Auth__AllowSelfRegistration=false                                # default; leave it off
```

With Docker Compose these come from `.env` (see `.env.example`). Rotate the JWT key by deploying a new value: every access and refresh token issued with the old key stops working and users sign in again.

## 3. Release procedure

1. **Before**: `dotnet build Nuvanta.slnx -c Release -warnaserror`, `dotnet test Nuvanta.slnx`, `npm --prefix frontend test -- --watch=false`, `npm --prefix frontend run build` all pass (CI does the same plus the Docker end-to-end job). `dotnet list package --vulnerable` and `npm audit --omit=dev` show nothing.
2. **Back up the target database** and prove the backup restores (section 4). Name the approver and the operator, and the release window.
3. **Staging first**: apply the scripts to a copy of production, deploy, run the smoke tests (section 6).
4. **Database**: run the scripts that production has not seen, in order. The scripts only add (tables, columns, indexes, triggers, permissions); none drops or rewrites data. Record the highest GROUP number applied (the migration record, section 5).
5. **Deploy** the API and the web image; set the environment variables; start. Check `GET /api/v1/health`.
6. **Smoke tests** (section 6). If any fails, roll back (section 7).
7. **Hand over**: release notes, the migration record, backup evidence, smoke-test report.

## 4. Backup and restore

Back up (full) before every release and on a schedule:

```sql
BACKUP DATABASE nuvanta TO DISK = N'<backup folder>\nuvanta_<yyyymmdd>.bak' WITH INIT;   -- add COMPRESSION on editions that support it (not Express)
RESTORE VERIFYONLY FROM DISK = N'<backup folder>\nuvanta_<yyyymmdd>.bak';
```

Prove the restore into a differently named database (never over the live one):

```sql
RESTORE DATABASE nuvanta_restore_check FROM DISK = N'<file>.bak'
  WITH MOVE N'nuvanta' TO N'<data folder>\nuvanta_restore_check.mdf', MOVE N'nuvanta_log' TO N'<data folder>\nuvanta_restore_check.ldf';
-- count the tables and a few key rows, then
DROP DATABASE nuvanta_restore_check;
```

**Backup evidence (2026-12-05, SQL Server Express):** full backup of the development database taken before it was rebuilt; `RESTORE VERIFYONLY` reported "The backup set on file 1 is valid"; restored into `nuvanta_restore_check`: 46 tables, 15 users, 62 budgets, 27 payments, 664 audit rows, as in the source; the check database was dropped afterwards. RTO / RPO targets are still to be set by the team (NFR-REL-02).

## 5. Database migration record

| Script | Adds |
|---|---|
| GROUP1 to 8 | Original 41 tables, seed data |
| GROUP9 | `RefreshTokens`, `PasswordResetTokens` |
| GROUP10 | Hierarchy columns, roles, permission catalogue, role matrix, demo users |
| GROUP11 | Unique indexes (payment reference, ledger source, cash per payment, invoice number), `Notifications` |
| GROUP12 | `ApprovalRuleSteps`, approval tiers (50,000 / 250,000: proposal, edit in the screen) |
| GROUP13 | `rowversion` on budgets, allocations, invoices (concurrency) |
| GROUP14 | `AnomalyReviews` |
| GROUP15 | Login lockout columns, one active purchase order per request, `System.Health` permission |
| GROUP16 | Trigger that blocks UPDATE and DELETE on `AuditLogs` |
| GROUP17 | Payment status `Completed` becomes `Paid` (Processing and Refunded are new statuses) |
| GROUP18 | `Attachments` and `AttachmentContent` tables |
| GROUP20 | `Budgets.OpeningCash` (cash on hand at the start of the period; existing budgets start at 0) |
| GROUP19 | Currency `SAR` becomes `EGP` on companies, budgets, orders, invoices, ledger entries and cash accounts (amounts unchanged, no exchange rate) |

Every database needs every script; after a release the highest GROUP applied is recorded here and in the release notes.

## 6. Smoke tests after deployment

| Area | Check |
|---|---|
| Availability | The site loads; `GET /api/v1/health` answers 200 |
| Database | `GET /api/v1/health/database` (administrator) answers 200 with all 46 tables readable |
| Authentication | A valid user signs in; a wrong password is refused; sign-out and an expired session send the user to the login page |
| Authorization | An employee sees only their own requests; a finance user cannot open the user list; `curl` without a token gets 401 |
| Core workflow | Run `tests/smoke/walkthrough.py` (only on staging or a throw-away copy: it creates data) |
| Concurrency | `concurrency.py` and `payment_race.py` on staging |
| Chatbot | A help question is answered; a request to approve something is refused |
| Reset email | Request a password reset for a staging user and receive the email |
| Operations | Logs reach the log store, a backup ran last night, alerts are on |

## 7. Rollback

Triggers: critical outage, data corruption, sign-in failure, a security incident, a failed smoke test.

1. Redeploy the previous image tags (keep the last known-good images and the previous `.env`).
2. The scripts only add, so the previous application version runs on the newer schema (the new columns have defaults). Do **not** restore the database unless data is corrupted: a restore throws away everything written since the backup. If it is needed, assess what was written, then restore the pre-release backup into a new database, check it, and switch the connection string; the person authorised to do this is named at the release.
3. Record the version, time, operator, highest script applied and the incident.

## 8. Operations handover

- **Monitor**: availability of `/api/v1/health`, response times and error rate (a 5xx or `INTERNAL_ERROR` with a `traceId` can be found in the logs by that id), CPU, memory, disk and SQL Server health, backup completion and a restore check each quarter.
- **Logs**: the API writes to the container's standard output; ship them to a store with restricted access and a retention period set by the organization. They hold no passwords, tokens or reset tokens.
- **Audit log**: in the database (`AuditLogs`), visible to users with `Audit.View`; it cannot be changed or deleted. Plan how long to keep it and archive by copying, never by deleting.
- **Accounts**: users are created by an administrator; a locked user is unlocked by a password reset or by reactivation.
- **Patching**: update the .NET runtime image, nginx, SQL Server and the npm and NuGet packages regularly; re-run the vulnerability checks.
- **Network**: expose only the web port; do not publish SQL Server (the compose file keeps it internal); terminate TLS in front of nginx and redirect HTTP to HTTPS.
- **Windows with Docker Engine in WSL**: containers stop when no WSL session is open; keep one open (`wsl -d <distro> -e sleep infinity`) or use Docker Desktop or a Linux host.
