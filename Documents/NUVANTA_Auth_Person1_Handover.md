# NUVANTA — Person 1 (Authentication Core) Handover Contract

## 1. Local Setup (Secrets — Never Commit to Git)
Run from the solution root (`DEPI-Graduation-Project-NUVANTA`):

```powershell
dotnet user-secrets set "Jwt:Key" "NuvantaSuperSecretSigningKey_ChangeMe_2026_32CharsMin!" --project backend/Nuvanta.API
# Optional (only if you want to log in with the seeded placeholder users in Development):
dotnet user-secrets set "Auth:DevSeedPassword" "Nuvanta@123" --project backend/Nuvanta.API
```

Run the new SQL script `database/NUVANTA_GROUP9_AUTH_TOKENS_SQLSERVER.sql` on the `nuvanta` database to create `dbo.RefreshTokens` and `dbo.PasswordResetTokens` without modifying any of the existing 41 tables.

## 2. JWT Claims Contract (For Person 2 — Authorization & Data Scope)
Every valid access token issued by `JwtTokenService` includes:
- `sub` & `uid` & `ClaimTypes.NameIdentifier`: `UserID` (int)
- `email` & `ClaimTypes.Email`: normalized user email
- `ClaimTypes.Name`: user full name
- `company_id`: `CompanyID` (int)
- `branch_id`: `BranchID` (int, present if assigned)
- `department_id`: `DepartmentID` (int, present if assigned)
- `ClaimTypes.Role`: one claim per assigned role from `UserRoles` / `Roles`
- `permission`: one claim per permission from `RolePermissions` / `Permissions`

## 3. Accessing Current User in Application / API Services
Inject `ICurrentUserService` (`Nuvanta.Application.Interfaces.ICurrentUserService`):
- `UserId` (`int?`)
- `CompanyId` (`int?`)
- `BranchId` (`int?`)
- `DepartmentId` (`int?`)
- `Email` (`string?`)
- `Roles` (`IReadOnlyList<string>`)
- `Permissions` (`IReadOnlyList<string>`)
- `IsAuthenticated` (`bool`)

## 4. Implemented Endpoints (Available at both `/api/auth/...` and `/api/v1/auth/...`)
- `POST /api/auth/register` — Public registration, **disabled by default** (403 `REGISTRATION_DISABLED`); enable only with `Auth:AllowSelfRegistration=true`. When enabled it assigns the safe default `Employee` role only. Accounts are normally created by an administrator (`POST /api/v1/users`).
- `POST /api/auth/login` — Validates email, `IsActive`, and password hash; rate-limited (10 req/min/IP); returns generic failure message.
- `POST /api/auth/refresh` — Rotates refresh token, stores SHA-256 hash only, revokes old token, and revokes all user sessions if reuse is detected.
- `POST /api/auth/logout` — Revokes provided refresh token or all active sessions for the authenticated user.
- `POST /api/auth/forgot-password` — Issues single-use expiring reset token without disclosing whether the email exists.
- `POST /api/auth/reset-password` — Validates single-use token, updates password hash, and revokes active refresh tokens.
- `POST /api/auth/change-password` — `[Authorize]` endpoint requiring current password and revoking old refresh tokens.
- `GET /api/auth/me` — `[Authorize]` endpoint returning profile, roles, permissions, and scope (`companyId`, `branchId`, `departmentId`).
