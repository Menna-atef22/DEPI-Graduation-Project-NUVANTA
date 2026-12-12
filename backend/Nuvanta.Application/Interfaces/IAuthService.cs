using Nuvanta.Application.DTOs.Auth;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>Authentication: registration, login, token refresh, logout and password handling.</summary>
public interface IAuthService
{
    /// <summary>
    /// Registers a new user. Self-registration is off by default and can be enabled by configuration.
    /// </summary>
    /// <returns>The tokens and profile, or a failure.</returns>
    Task<GenericResult<AuthResponseDto>> RegisterAsync(RegisterRequestDto request, string? deviceInfo, CancellationToken ct = default);
    /// <summary>
    /// Checks the credentials and issues an access token and a refresh token. Repeated failures lock the account for a while.
    /// </summary>
    /// <returns>The tokens and profile, or a failure such as <c>INVALID_CREDENTIALS</c> or <c>ACCOUNT_LOCKED</c>.</returns>
    Task<GenericResult<AuthResponseDto>> LoginAsync(LoginRequestDto request, string? deviceInfo, CancellationToken ct = default);
    /// <summary>
    /// Exchanges a refresh token for a new pair of tokens. The old refresh token is revoked (rotation), and reuse of a revoked token is rejected.
    /// </summary>
    /// <returns>New tokens or a failure.</returns>
    Task<GenericResult<AuthResponseDto>> RefreshAsync(RefreshTokenRequestDto request, string? deviceInfo, CancellationToken ct = default);
    /// <summary>
    /// Revokes a refresh token.
    /// </summary>
    /// <returns>Success or a failure.</returns>
    Task<Result> LogoutAsync(LogoutRequestDto request, CancellationToken ct = default);
    /// <summary>
    /// Starts a password reset. The answer is the same whether or not the address exists, so it cannot be used to discover accounts.
    /// </summary>
    /// <returns>A neutral response.</returns>
    Task<GenericResult<ForgotPasswordResponseDto>> ForgotPasswordAsync(ForgotPasswordRequestDto request, CancellationToken ct = default, string? requestOrigin = null);
    /// <summary>
    /// Sets a new password with a valid single-use reset token and revokes the existing sessions.
    /// </summary>
    /// <returns>Success or a failure.</returns>
    Task<Result> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken ct = default);
    /// <summary>
    /// Changes the password of the signed-in user after checking the current one.
    /// </summary>
    /// <returns>Success or a failure.</returns>
    Task<Result> ChangePasswordAsync(ChangePasswordRequestDto request, CancellationToken ct = default);
    /// <summary>
    /// Gets the profile, roles and permissions of the signed-in user.
    /// </summary>
    /// <returns>The profile or a failure.</returns>
    Task<GenericResult<CurrentUserProfileDto>> GetMeAsync(CancellationToken ct = default);
}
