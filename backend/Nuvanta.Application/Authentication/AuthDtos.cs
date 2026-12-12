namespace Nuvanta.Application.Authentication;

/// <summary>The data a person sends to register a new account.</summary>
public sealed record RegisterRequestDto(
    string FirstName,
    string LastName,
    string Email,
    string Password,
    int? CompanyId = null,
    int? BranchId = null,
    int? DepartmentId = null);

/// <summary>The e-mail and password sent to sign in.</summary>
public sealed record LoginRequestDto(
    string Email,
    string Password);

/// <summary>The refresh token sent to get a new access token.</summary>
public sealed record RefreshTokenRequestDto(
    string RefreshToken);

/// <summary>The refresh token to revoke when signing out.</summary>
public sealed record LogoutRequestDto(
    string? RefreshToken = null,
    bool RevokeAllSessions = false);

/// <summary>The e-mail address that asks for a password reset.</summary>
public sealed record ForgotPasswordRequestDto(
    string Email);

/// <summary>The neutral answer to a reset request. It is the same whether or not the address exists.</summary>
public sealed record ForgotPasswordResponseDto(
    string Message,
    string? DevResetToken = null);

/// <summary>The reset token and the new password.</summary>
public sealed record ResetPasswordRequestDto(
    string Email,
    string Token,
    string NewPassword);

/// <summary>The current and the new password of the signed-in user.</summary>
public sealed record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword);

/// <summary>The company, branch and department a user belongs to.</summary>
public sealed record UserScopeDto(
    int CompanyId,
    int? BranchId,
    int? DepartmentId);

/// <summary>The short profile returned together with the tokens after sign-in.</summary>
public sealed record AuthenticatedUserSummaryDto(
    int Id,
    string DisplayName,
    string Email,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    UserScopeDto Scope);

/// <summary>The result of a successful sign-in or token refresh: the tokens, their expiry and the user summary.</summary>
public sealed record AuthResponseDto(
    string AccessToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    string RefreshToken,
    DateTime RefreshTokenExpiresAtUtc,
    AuthenticatedUserSummaryDto User);

/// <summary>The full profile of the signed-in user with roles and permissions.</summary>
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
