# Security checklist (Stage 8, section 8 and the authentication guide)

Reviewed 2026-12-05 against the code, the running system and the tests. **Met** = verified; **Partly** = what is missing is stated; **Open** = not done.

| # | Item | Status | Evidence / note |
|---|---|---|---|
| 1 | Secrets and connection strings are not committed; user secrets locally, a secret store in production | Met | `appsettings.json` has no secret; CI job `secrets-check`; `.env` is git-ignored; JWT key, connection string, SMTP password, seed password all come from user-secrets or environment variables |
| 2 | HTTPS outside local development | Partly | The API redirects to HTTPS and sends HSTS outside Development. nginx in `docker-compose` serves HTTP on port 8080: TLS must be terminated in front of it (reverse proxy / load balancer / certificate); see `Deployment_Guide.md` |
| 3 | Passwords never stored in plain text | Met | ASP.NET Core `PasswordHasher`; seeded users carry a placeholder hash that only works in Development |
| 4 | Server-side input validation, parameterised queries | Met | FluentValidation + service rules; EF Core only (no raw SQL in the application); 400 contract with `errors` |
| 5 | Least privilege for application and database accounts | Partly | Permission-based API access; the Docker stack connects to SQL Server as `sa`. Production should use a dedicated login with data read / write only (no DDL): the application never changes the schema |
| 6 | CORS restricted to approved origins | Met | `Cors:AllowedOrigins`; without it only Development allows the local ports and any other environment allows no cross-origin caller. In Docker the site and API share one origin through nginx |
| 7 | Rate limits on login, password reset and sensitive endpoints | Met | 10 per minute per client address on `/auth/*` (the address is the real client behind nginx: `ForwardedHeaders:Enabled`); 10 per minute per user on the chatbot; lockout after 5 wrong passwords (15 minutes) |
| 8 | IDOR: ownership and scope checked on every relevant request | Met | Company isolation on every by-id lookup (404 for another company); own / department scope for requests, budgets, users, dashboard. Tests: `AuthorizationTests`, `CompaniesScopeTests`, `DataScopeApiTests` |
| 9 | File uploads validated | Met | Extension allow-list, magic-byte check, 5 MB cap, 20 per record, safe download name, access only through a reachable parent record. `AttachmentTests`, `AttachmentsApiTests` |
| 10 | Sensitive values out of logs; log access and retention defined | Partly | No passwords, tokens or reset tokens are logged; EF parameter values are not logged; audit rows mask secrets. A log retention period and who may read logs are for the operator to set (see `Deployment_Guide.md`) |
| 11 | Dependencies reviewed for known vulnerabilities | Met | `dotnet list package --vulnerable --include-transitive`: none; `npm audit --omit=dev`: 0. Re-run before every release |
| 12 | Every protected endpoint refuses no token (401) and a user without the permission (403) | Met | `EveryEndpointIsGuardedTests` enumerates all 123 endpoints of the running application |
| 13 | Company A cannot read company B | Met | Tests above; `/companies` returns only the caller's company |
| 14 | Department user cannot read another department's records | Met | Purchase requests, budgets (only the own share), users, dashboard figures. Not scoped by department on purpose: orders, receipts, inventory, invoices, payments, ledger (functional permissions; `DataScope_Matrix.md`) |
| 15 | A user cannot grant themselves a privileged role; the attempt is audited | Met | Role escalation guard, rank guard, no changing your own roles; refused attempts are written to the audit log as `<Controller>.<Action>.Denied`. Tests: `UserRankGuardTests`, `DeniedAttemptsAuditTests` |
| 16 | Disabled or locked user cannot sign in | Met | Inactive users and locked accounts refused (423 `ACCOUNT_LOCKED`); a deactivated user's refresh token stops working at once, their access token expires within 30 minutes |
| 17 | Expired or revoked refresh token rejected; rotation and reuse detection | Met | Hashed tokens, rotation, reuse revokes every session of the user |
| 18 | Password reset: generic answer, expiring single-use token, sent by email only | Met | The token is returned in the response only in Development; a new request cancels earlier links; sessions are revoked after a reset. Needs SMTP configured to work in production |
| 19 | Errors do not expose stack traces, SQL, secrets | Met | `ExceptionHandlingMiddleware` returns problem+json with `code` and `traceId`; detail only in Development |
| 20 | Audit trail of sensitive actions with actor, time, old and new value; cannot be silently deleted | Met | EF interceptor writes old / new values; denied attempts audited; trigger `TR_AuditLogs_Immutable` blocks UPDATE and DELETE (GROUP16) |
| 21 | API answers are not cached | Met | `Cache-Control: no-store` on every `/api` response. Test: `CacheHeadersTests` |
| 22 | Browser hardening | Met | Content-Security-Policy (own origin only), X-Frame-Options, nosniff, Referrer-Policy, Permissions-Policy, COOP; no third-party script or font |
| 23 | Browser token storage | Partly | Tokens are in `sessionStorage` (cleared when the tab closes), not `localStorage`, and the CSP limits script injection. The guide prefers `HttpOnly` cookies for the refresh token: not done |
| 24 | Maker-checker on financial approvals | Met | Budget, purchase request, payment confirmation, ledger reversal |
| 25 | No real money moves | Met | Sandbox and recorded external transfers only |

## Known residual risks (for the sign-off)

- A Platform Administrator can create a user with the CEO role and sign in as them: user management is the administrator's job and nobody else holds it. Mitigation: every such action is in the audit log; consider two-person approval of role changes in a later phase.
- Locking works per account, so someone who knows an address can lock that account for 15 minutes with five wrong passwords. The per-address rate limit and the reset flow (which unlocks) limit the harm.
- An access token stays valid until it expires (30 minutes) after the user is deactivated or their roles change.
- The Docker stack uses `sa` and plain HTTP between the containers; use a restricted login and a TLS terminator in production.

Sign-off (technical lead): ____________________   Date: ____________
