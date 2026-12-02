namespace Nuvanta.Application.DTOs.Auth;

public sealed record RegisterRequestDto(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    int? CompanyId = null,
    int? BranchId = null,
    int? DepartmentId = null);

public sealed record LoginRequestDto(
    string Email,
    string Password);

public sealed record RefreshTokenRequestDto(
    string RefreshToken);

public sealed record LogoutRequestDto(
    string? RefreshToken = null,
    bool RevokeAllSessions = false);

public sealed record ForgotPasswordRequestDto(
    string Email);

public sealed record ForgotPasswordResponseDto(
    string Message,
    string? DevResetToken = null);

public sealed record ResetPasswordRequestDto(
    string Email,
    string Token,
    string NewPassword);

public sealed record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword);

public sealed record UserScopeDto(
    int CompanyId,
    int? BranchId,
    int? DepartmentId);

public sealed record AuthenticatedUserSummaryDto(
    int Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    UserScopeDto Scope);

public sealed record AuthResponseDto(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    AuthenticatedUserSummaryDto User);

public sealed record CurrentUserProfileDto(
    int Id,
    string FirstName,
    string LastName,
    string DisplayName,
    string Email,
    bool IsActive,
    DateTime? LastLoginAt,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    UserScopeDto Scope);
