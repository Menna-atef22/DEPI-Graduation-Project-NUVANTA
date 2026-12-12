using Nuvanta.Domain.Authentication;
using Nuvanta.Application.Services;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Authentication;

/// <summary>Login, token and password logic. Failed logins are counted and lock the account, and every token stored is a hash.</summary>
public sealed class AuthService : IAuthService
{
    private const string InvalidCredentialsMessage = "Invalid email or password.";
    private const string DefaultSelfRegisterRole = "Employee";

    private readonly IUnitOfWork _uow;
    private readonly IJwtTokenService _jwt;
    private readonly ICurrentUserService _currentUser;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IConfiguration _config;
    private readonly IHostEnvironment _env;
    private readonly ILogger<AuthService> _logger;
    private readonly IEmailSender _email;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public AuthService(
        IUnitOfWork uow,
        IJwtTokenService jwt,
        ICurrentUserService currentUser,
        IPasswordHasher<User> passwordHasher,
        IConfiguration config,
        IHostEnvironment env,
        ILogger<AuthService> logger,
        IEmailSender email)
    {
        _email = email;
        _uow = uow;
        _jwt = jwt;
        _currentUser = currentUser;
        _passwordHasher = passwordHasher;
        _config = config;
        _env = env;
        _logger = logger;
    }

    /// <inheritdoc />
    public async Task<GenericResult<AuthResponseDto>> RegisterAsync(
        RegisterRequestDto request,
        string? deviceInfo,
        CancellationToken ct = default)
    {
        // Public sign-up is OFF unless explicitly enabled (Auth:AllowSelfRegistration=true): in an ERP, accounts are
        // created by an administrator (POST /api/v1/users), never by an anonymous caller choosing a company.
        if (!_config.GetValue("Auth:AllowSelfRegistration", false))
            return GenericResult<AuthResponseDto>.Failure("REGISTRATION_DISABLED", "Self-registration is disabled. Ask an administrator to create your account.");

        if (string.IsNullOrWhiteSpace(request.FirstName) ||
            string.IsNullOrWhiteSpace(request.LastName) ||
            string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return GenericResult<AuthResponseDto>.Failure("VALIDATION_ERROR", "FirstName, LastName, Email, and Password are required.");
        }

        var normalizedEmail = NormalizeEmail(request.Email);
        if (!IsValidEmail(normalizedEmail))
            return GenericResult<AuthResponseDto>.Failure("INVALID_EMAIL", "Please provide a valid email address.");

        if (!IsStrongPassword(request.Password))
            return GenericResult<AuthResponseDto>.Failure("WEAK_PASSWORD", "Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.");

        var userRepo = _uow.Repository<User>();
        var exists = await userRepo.AnyAsync(u => u.Email.ToLower() == normalizedEmail, ct);
        if (exists)
            return GenericResult<AuthResponseDto>.Failure("EMAIL_IN_USE", "An account with this email already exists.");

        var companyRepo = _uow.Repository<Company>();
        var companyId = request.CompanyId ?? (await companyRepo.FirstOrDefaultAsync(c => c.IsActive, ct))?.CompanyID ?? 1;
        var companyExists = await companyRepo.AnyAsync(c => c.CompanyID == companyId && c.IsActive, ct);
        if (!companyExists)
            return GenericResult<AuthResponseDto>.Failure("INVALID_COMPANY", "Target company was not found or is inactive.");

        if (request.BranchId.HasValue)
        {
            var branchExists = await _uow.Repository<Branch>().AnyAsync(b => b.BranchID == request.BranchId.Value && b.CompanyID == companyId, ct);
            if (!branchExists)
                return GenericResult<AuthResponseDto>.Failure("INVALID_BRANCH", "Branch does not belong to the selected company.");
        }

        if (request.DepartmentId.HasValue)
        {
            var deptExists = await _uow.Repository<Department>().AnyAsync(d => d.DepartmentID == request.DepartmentId.Value && d.CompanyID == companyId, ct);
            if (!deptExists)
                return GenericResult<AuthResponseDto>.Failure("INVALID_DEPARTMENT", "Department does not belong to the selected company.");
        }

        var now = DateTime.UtcNow;
        var user = new User
        {
            CompanyID = companyId,
            BranchID = request.BranchId,
            DepartmentID = request.DepartmentId,
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Email = normalizedEmail,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now,
            LastLoginAt = now
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

        await userRepo.AddAsync(user, ct);
        await _uow.SaveChangesAsync(ct);

        var roleRepo = _uow.Repository<Role>();
        var safeRole = await roleRepo.FirstOrDefaultAsync(
            r => r.RoleName == DefaultSelfRegisterRole && (r.CompanyID == null || r.CompanyID == companyId),
            ct);

        if (safeRole is null)
        {
            safeRole = new Role
            {
                CompanyID = companyId,
                RoleName = DefaultSelfRegisterRole,
                Description = "Default requester/employee role created via self-registration"
            };
            await roleRepo.AddAsync(safeRole, ct);
            await _uow.SaveChangesAsync(ct);
        }

        await _uow.Repository<UserRole>().AddAsync(new UserRole
        {
            UserID = user.UserID,
            RoleID = safeRole.RoleID,
            AssignedAt = now
        }, ct);
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("User {UserId} registered in company {CompanyId}", user.UserID, user.CompanyID);

        var authResponse = await IssueTokensAndBuildResponseAsync(user, deviceInfo, ct);
        return GenericResult<AuthResponseDto>.Success(authResponse);
    }

    /// <inheritdoc />
    public async Task<GenericResult<AuthResponseDto>> LoginAsync(
        LoginRequestDto request,
        string? deviceInfo,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
            return GenericResult<AuthResponseDto>.Failure("INVALID_CREDENTIALS", InvalidCredentialsMessage);

        var normalizedEmail = NormalizeEmail(request.Email);
        var userRepo = _uow.Repository<User>();
        var userSummary = await userRepo.FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, ct);

        if (userSummary is null)
        {
            _logger.LogWarning("Failed login attempt for unknown account");
            return GenericResult<AuthResponseDto>.Failure("INVALID_CREDENTIALS", InvalidCredentialsMessage);
        }

        var trackedUser = await userRepo.GetByIdAsync(userSummary.UserID, ct);
        if (trackedUser is null || !trackedUser.IsActive)
        {
            _logger.LogWarning("Login rejected for inactive or missing user {UserId}", userSummary.UserID);
            return GenericResult<AuthResponseDto>.Failure("INVALID_CREDENTIALS", InvalidCredentialsMessage);
        }

        // a locked account refuses even the right password until the lock runs out
        var now = DateTime.UtcNow;
        if (trackedUser.LockoutEndUtc is { } lockedUntil && lockedUntil > now)
        {
            _logger.LogWarning("Login refused for locked user {UserId}", trackedUser.UserID);
            return GenericResult<AuthResponseDto>.Failure("ACCOUNT_LOCKED", LockedMessage(lockedUntil - now));
        }

        var verificationResult = VerifyPasswordWithFallback(trackedUser, request.Password);
        if (verificationResult == PasswordVerificationResult.Failed)
        {
            _logger.LogWarning("Failed login attempt for user {UserId}", trackedUser.UserID);

            // N wrong passwords in a row lock the account for a while (Auth:MaxFailedAttempts / Auth:LockoutMinutes)
            var maxAttempts = _config.GetValue("Auth:MaxFailedAttempts", 5);
            trackedUser.FailedLoginCount++;
            if (maxAttempts > 0 && trackedUser.FailedLoginCount >= maxAttempts)
            {
                var span = TimeSpan.FromMinutes(_config.GetValue("Auth:LockoutMinutes", 15));
                trackedUser.LockoutEndUtc = now + span;
                trackedUser.FailedLoginCount = 0;
                await _uow.SaveChangesAsync(ct);
                _logger.LogWarning("User {UserId} locked for {Minutes} minutes after repeated failures", trackedUser.UserID, span.TotalMinutes);
                return GenericResult<AuthResponseDto>.Failure("ACCOUNT_LOCKED", LockedMessage(span));
            }
            await _uow.SaveChangesAsync(ct);
            return GenericResult<AuthResponseDto>.Failure("INVALID_CREDENTIALS", InvalidCredentialsMessage);
        }
        trackedUser.FailedLoginCount = 0;
        trackedUser.LockoutEndUtc = null;

        if (verificationResult == PasswordVerificationResult.SuccessRehashNeeded)
        {
            trackedUser.PasswordHash = _passwordHasher.HashPassword(trackedUser, request.Password);
        }

        trackedUser.LastLoginAt = DateTime.UtcNow;
        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("User {UserId} authenticated successfully", trackedUser.UserID);

        var authResponse = await IssueTokensAndBuildResponseAsync(trackedUser, deviceInfo, ct);
        return GenericResult<AuthResponseDto>.Success(authResponse);
    }

    /// <inheritdoc />
    public async Task<GenericResult<AuthResponseDto>> RefreshAsync(
        RefreshTokenRequestDto request,
        string? deviceInfo,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return GenericResult<AuthResponseDto>.Failure("INVALID_REFRESH_TOKEN", "Refresh token is required.");

        var tokenHash = _jwt.HashToken(request.RefreshToken.Trim());
        var refreshRepo = _uow.Repository<RefreshToken>();
        var existing = await refreshRepo.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);

        if (existing is null)
            return GenericResult<AuthResponseDto>.Failure("INVALID_REFRESH_TOKEN", "Invalid or expired refresh token.");

        var trackedToken = await refreshRepo.GetByIdAsync(existing.RefreshTokenID, ct);
        if (trackedToken is null)
            return GenericResult<AuthResponseDto>.Failure("INVALID_REFRESH_TOKEN", "Invalid or expired refresh token.");

        if (trackedToken.RevokedAtUtc.HasValue)
        {
            _logger.LogWarning("Refresh token reuse detected for user {UserId}. Revoking all active sessions.", trackedToken.UserID);
            await RevokeAllUserRefreshTokensAsync(trackedToken.UserID, ct);
            return GenericResult<AuthResponseDto>.Failure("TOKEN_REUSE_DETECTED", "Session compromised. Please log in again.");
        }

        if (trackedToken.ExpiresAtUtc <= DateTime.UtcNow)
        {
            trackedToken.RevokedAtUtc = DateTime.UtcNow;
            await _uow.SaveChangesAsync(ct);
            return GenericResult<AuthResponseDto>.Failure("REFRESH_TOKEN_EXPIRED", "Refresh token has expired.");
        }

        var user = await _uow.Repository<User>().GetByIdAsync(trackedToken.UserID, ct);
        if (user is null || !user.IsActive)
        {
            trackedToken.RevokedAtUtc = DateTime.UtcNow;
            await _uow.SaveChangesAsync(ct);
            return GenericResult<AuthResponseDto>.Failure("ACCOUNT_INACTIVE", "User account is inactive.");
        }

        var newRawRefresh = _jwt.GenerateSecureRandomToken();
        var newRefreshHash = _jwt.HashToken(newRawRefresh);
        var refreshDays = _config.GetValue<int?>("Jwt:RefreshTokenDays") ?? 7;
        var now = DateTime.UtcNow;
        var newRefreshExpires = now.AddDays(refreshDays);

        trackedToken.RevokedAtUtc = now;
        trackedToken.ReplacedByTokenHash = newRefreshHash;

        await refreshRepo.AddAsync(new RefreshToken
        {
            UserID = user.UserID,
            TokenHash = newRefreshHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = newRefreshExpires,
            DeviceInfo = deviceInfo
        }, ct);

        await _uow.SaveChangesAsync(ct);

        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(user.UserID, ct);
        var (accessToken, accessExpires) = _jwt.GenerateAccessToken(user, roles, permissions);

        return GenericResult<AuthResponseDto>.Success(BuildAuthResponse(
            user, accessToken, accessExpires, newRawRefresh, newRefreshExpires, roles, permissions));
    }

    /// <inheritdoc />
    public async Task<Result> LogoutAsync(LogoutRequestDto request, CancellationToken ct = default)
    {
        var refreshRepo = _uow.Repository<RefreshToken>();

        if (request.RevokeAllSessions && _currentUser.UserId.HasValue)
        {
            await RevokeAllUserRefreshTokensAsync(_currentUser.UserId.Value, ct);
            _logger.LogInformation("All sessions revoked for user {UserId}", _currentUser.UserId.Value);
            return new Result(true, null, null);
        }

        if (!string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            var tokenHash = _jwt.HashToken(request.RefreshToken.Trim());
            var token = await refreshRepo.FirstOrDefaultAsync(rt => rt.TokenHash == tokenHash, ct);
            if (token is not null)
            {
                var tracked = await refreshRepo.GetByIdAsync(token.RefreshTokenID, ct);
                if (tracked is not null && !tracked.RevokedAtUtc.HasValue)
                {
                    tracked.RevokedAtUtc = DateTime.UtcNow;
                    await _uow.SaveChangesAsync(ct);
                }
            }
        }
        else if (_currentUser.UserId.HasValue)
        {
            await RevokeAllUserRefreshTokensAsync(_currentUser.UserId.Value, ct);
        }

        return new Result(true, null, null);
    }

    /// <inheritdoc />
    public async Task<GenericResult<ForgotPasswordResponseDto>> ForgotPasswordAsync(
        ForgotPasswordRequestDto request,
        CancellationToken ct = default,
        string? requestOrigin = null)
    {
        const string genericMsg = "If an account with that email exists, password reset instructions have been issued.";

        if (string.IsNullOrWhiteSpace(request.Email))
            return GenericResult<ForgotPasswordResponseDto>.Success(new ForgotPasswordResponseDto(genericMsg));

        var normalizedEmail = NormalizeEmail(request.Email);
        var user = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail && u.IsActive, ct);

        if (user is null)
        {
            return GenericResult<ForgotPasswordResponseDto>.Success(new ForgotPasswordResponseDto(genericMsg));
        }

        var rawResetToken = _jwt.GenerateSecureRandomToken();
        var tokenHash = _jwt.HashToken(rawResetToken);
        var expiryMinutes = _config.GetValue<int?>("Jwt:PasswordResetMinutes") ?? 30;
        var now = DateTime.UtcNow;

        // a new request cancels the earlier ones: only the latest link works
        var earlier = await _uow.Repository<PasswordResetToken>().FindAsync(t => t.UserID == user.UserID && t.UsedAtUtc == null && t.ExpiresAtUtc > now, ct);
        foreach (var old in earlier)
        {
            var tracked = await _uow.Repository<PasswordResetToken>().GetByIdAsync(old.PasswordResetTokenID, ct);
            if (tracked is not null) tracked.UsedAtUtc = now;
        }

        await _uow.Repository<PasswordResetToken>().AddAsync(new PasswordResetToken
        {
            UserID = user.UserID,
            TokenHash = tokenHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.AddMinutes(expiryMinutes)
        }, ct);

        await _uow.SaveChangesAsync(ct);

        _logger.LogInformation("Password reset token generated for user {UserId}", user.UserID);

        // the token only ever leaves the server inside this email (Development also returns it, below)
        var baseUrl = ResetLinkBase.Resolve(requestOrigin, _config["App:PublicBaseUrl"] ?? "http://localhost:4200",
            _config.GetSection("Cors:AllowedOrigins").GetChildren().Select(c => c.Value ?? "").Where(v => v.Length > 0), _env.IsDevelopment());
        var link = $"{baseUrl}/reset-password?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(rawResetToken)}";
        var sent = await _email.SendAsync(user.Email, "Reset your NUVANTA password",
            $"Hello {user.FirstName},{Environment.NewLine}{Environment.NewLine}" +
            "Someone asked to reset the password of this NUVANTA account. " +
            $"Open this link within {expiryMinutes} minutes to choose a new password:{Environment.NewLine}{Environment.NewLine}{link}{Environment.NewLine}{Environment.NewLine}" +
            "If it was not you, ignore this message: your password stays as it is.", ct);
        if (!sent) _logger.LogWarning("The password reset email for user {UserId} could not be sent.", user.UserID);

        var devToken = _env.IsDevelopment() ? rawResetToken : null;
        return GenericResult<ForgotPasswordResponseDto>.Success(new ForgotPasswordResponseDto(genericMsg, devToken));
    }

    /// <inheritdoc />
    public async Task<Result> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) ||
            string.IsNullOrWhiteSpace(request.Token) ||
            string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return new Result(false, "Email, token, and new password are required.", "VALIDATION_ERROR");
        }

        if (!IsStrongPassword(request.NewPassword))
            return new Result(false, "Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.", "WEAK_PASSWORD");

        var normalizedEmail = NormalizeEmail(request.Email);
        var userSummary = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail && u.IsActive, ct);
        if (userSummary is null)
            return new Result(false, "Invalid or expired reset token.", "INVALID_RESET_TOKEN");

        var tokenHash = _jwt.HashToken(request.Token.Trim());
        var resetRepo = _uow.Repository<PasswordResetToken>();
        var tokenRecord = await resetRepo.FirstOrDefaultAsync(
            t => t.UserID == userSummary.UserID && t.TokenHash == tokenHash,
            ct);

        if (tokenRecord is null || tokenRecord.UsedAtUtc.HasValue || tokenRecord.ExpiresAtUtc <= DateTime.UtcNow)
            return new Result(false, "Invalid or expired reset token.", "INVALID_RESET_TOKEN");

        var trackedUser = await _uow.Repository<User>().GetByIdAsync(userSummary.UserID, ct);
        var trackedToken = await resetRepo.GetByIdAsync(tokenRecord.PasswordResetTokenID, ct);
        if (trackedUser is null || trackedToken is null)
            return new Result(false, "Invalid or expired reset token.", "INVALID_RESET_TOKEN");

        trackedUser.PasswordHash = _passwordHasher.HashPassword(trackedUser, request.NewPassword);
        trackedUser.FailedLoginCount = 0;      // a reset is the way out of a lockout
        trackedUser.LockoutEndUtc = null;
        trackedToken.UsedAtUtc = DateTime.UtcNow;

        await _uow.SaveChangesAsync(ct);

        await RevokeAllUserRefreshTokensAsync(trackedUser.UserID, ct);

        _logger.LogInformation("Password reset completed for user {UserId}", trackedUser.UserID);
        return new Result(true, null, null);
    }

    /// <inheritdoc />
    public async Task<Result> ChangePasswordAsync(ChangePasswordRequestDto request, CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return new Result(false, "Authentication required.", "UNAUTHORIZED");

        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
            return new Result(false, "Current password and new password are required.", "VALIDATION_ERROR");

        if (!IsStrongPassword(request.NewPassword))
            return new Result(false, "Password must be at least 8 characters and include uppercase, lowercase, digit, and special character.", "WEAK_PASSWORD");

        var trackedUser = await _uow.Repository<User>().GetByIdAsync(_currentUser.UserId.Value, ct);
        if (trackedUser is null || !trackedUser.IsActive)
            return new Result(false, "User account not found or inactive.", "UNAUTHORIZED");

        var verify = VerifyPasswordWithFallback(trackedUser, request.CurrentPassword);
        if (verify == PasswordVerificationResult.Failed)
            return new Result(false, "Current password is incorrect.", "INVALID_CURRENT_PASSWORD");

        trackedUser.PasswordHash = _passwordHasher.HashPassword(trackedUser, request.NewPassword);
        await _uow.SaveChangesAsync(ct);

        await RevokeAllUserRefreshTokensAsync(trackedUser.UserID, ct);

        _logger.LogInformation("Password changed for user {UserId}", trackedUser.UserID);
        return new Result(true, null, null);
    }

    /// <inheritdoc />
    public async Task<GenericResult<CurrentUserProfileDto>> GetMeAsync(CancellationToken ct = default)
    {
        if (!_currentUser.UserId.HasValue)
            return GenericResult<CurrentUserProfileDto>.Failure("UNAUTHORIZED", "Authentication required.");

        var user = await _uow.Repository<User>().FirstOrDefaultAsync(u => u.UserID == _currentUser.UserId.Value, ct);
        if (user is null)
            return GenericResult<CurrentUserProfileDto>.Failure("NOT_FOUND", "User not found.");

        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(user.UserID, ct);

        var profile = new CurrentUserProfileDto(
            user.UserID,
            user.FirstName,
            user.LastName,
            $"{user.FirstName} {user.LastName}".Trim(),
            user.Email,
            user.IsActive,
            user.LastLoginAt,
            roles,
            permissions,
            new UserScopeDto(user.CompanyID, user.BranchID, user.DepartmentID));

        return GenericResult<CurrentUserProfileDto>.Success(profile);
    }

    private async Task<AuthResponseDto> IssueTokensAndBuildResponseAsync(User user, string? deviceInfo, CancellationToken ct)
    {
        var (roles, permissions) = await GetUserRolesAndPermissionsAsync(user.UserID, ct);
        var (accessToken, accessExpires) = _jwt.GenerateAccessToken(user, roles, permissions);

        var rawRefresh = _jwt.GenerateSecureRandomToken();
        var refreshHash = _jwt.HashToken(rawRefresh);
        var refreshDays = _config.GetValue<int?>("Jwt:RefreshTokenDays") ?? 7;
        var now = DateTime.UtcNow;
        var refreshExpires = now.AddDays(refreshDays);

        await _uow.Repository<RefreshToken>().AddAsync(new RefreshToken
        {
            UserID = user.UserID,
            TokenHash = refreshHash,
            CreatedAtUtc = now,
            ExpiresAtUtc = refreshExpires,
            DeviceInfo = deviceInfo
        }, ct);

        await _uow.SaveChangesAsync(ct);

        return BuildAuthResponse(user, accessToken, accessExpires, rawRefresh, refreshExpires, roles, permissions);
    }

    private static AuthResponseDto BuildAuthResponse(
        User user,
        string accessToken,
        DateTime accessExpires,
        string rawRefresh,
        DateTime refreshExpires,
        IReadOnlyList<string> roles,
        IReadOnlyList<string> permissions)
    {
        return new AuthResponseDto(
            accessToken,
            "Bearer",
            accessExpires,
            rawRefresh,
            refreshExpires,
            new AuthenticatedUserSummaryDto(
                user.UserID,
                $"{user.FirstName} {user.LastName}".Trim(),
                user.Email,
                roles,
                permissions,
                new UserScopeDto(user.CompanyID, user.BranchID, user.DepartmentID)));
    }

    private async Task<(IReadOnlyList<string> Roles, IReadOnlyList<string> Permissions)> GetUserRolesAndPermissionsAsync(
        int userId,
        CancellationToken ct)
    {
        var userRoles = await _uow.Repository<UserRole>().FindAsync(ur => ur.UserID == userId, ct, ur => ur.Role);
        var roleIds = userRoles.Select(ur => ur.RoleID).Distinct().ToList();
        var roleNames = userRoles
            .Where(ur => ur.Role is not null && !string.IsNullOrWhiteSpace(ur.Role.RoleName))
            .Select(ur => ur.Role.RoleName)
            .Distinct()
            .ToList();

        if (roleIds.Count == 0)
            return (roleNames, Array.Empty<string>());

        var rolePermissions = await _uow.Repository<RolePermission>()
            .FindAsync(rp => roleIds.Contains(rp.RoleID), ct, rp => rp.Permission);

        var permissionNames = rolePermissions
            .Where(rp => rp.Permission is not null && !string.IsNullOrWhiteSpace(rp.Permission.PermissionName))
            .Select(rp => rp.Permission.PermissionName)
            .Distinct()
            .ToList();

        return (roleNames, permissionNames);
    }

    private async Task RevokeAllUserRefreshTokensAsync(int userId, CancellationToken ct)
    {
        var refreshRepo = _uow.Repository<RefreshToken>();
        var activeTokens = await refreshRepo.FindAsync(rt => rt.UserID == userId && rt.RevokedAtUtc == null, ct);
        var now = DateTime.UtcNow;

        foreach (var item in activeTokens)
        {
            var tracked = await refreshRepo.GetByIdAsync(item.RefreshTokenID, ct);
            if (tracked is not null && !tracked.RevokedAtUtc.HasValue)
            {
                tracked.RevokedAtUtc = now;
            }
        }

        if (activeTokens.Count > 0)
            await _uow.SaveChangesAsync(ct);
    }

    private PasswordVerificationResult VerifyPasswordWithFallback(User user, string password)
    {
        if (string.IsNullOrWhiteSpace(user.PasswordHash))
            return PasswordVerificationResult.Failed;

        try
        {
            var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
            if (result != PasswordVerificationResult.Failed)
                return result;
        }
        catch (FormatException)
        {
        }

        if (_env.IsDevelopment())
        {
            var devSeedPassword = _config["Auth:DevSeedPassword"];
            if (!string.IsNullOrWhiteSpace(devSeedPassword) &&
                user.PasswordHash.StartsWith("$2y$10$abcdef", StringComparison.Ordinal) &&
                string.Equals(password, devSeedPassword, StringComparison.Ordinal))
            {
                return PasswordVerificationResult.SuccessRehashNeeded;
            }
        }

        return PasswordVerificationResult.Failed;
    }

    private static string LockedMessage(TimeSpan left)
        => $"Too many failed sign-in attempts. Try again in {Math.Max(1, (int)Math.Ceiling(left.TotalMinutes))} minute(s), or reset your password.";

    private static string NormalizeEmail(string email) => email.Trim().ToLowerInvariant();

    private static bool IsValidEmail(string email)
        => Regex.IsMatch(email, @"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

    private static bool IsStrongPassword(string password)
        => password.Length >= 8 &&
           password.Any(char.IsUpper) &&
           password.Any(char.IsLower) &&
           password.Any(char.IsDigit) &&
           password.Any(ch => !char.IsLetterOrDigit(ch));
}
