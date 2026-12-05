using Nuvanta.Application.DTOs.Auth;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public interface IAuthService
{
    Task<GenericResult<AuthResponseDto>> RegisterAsync(RegisterRequestDto request, string? deviceInfo, CancellationToken ct = default);
    Task<GenericResult<AuthResponseDto>> LoginAsync(LoginRequestDto request, string? deviceInfo, CancellationToken ct = default);
    Task<GenericResult<AuthResponseDto>> RefreshAsync(RefreshTokenRequestDto request, string? deviceInfo, CancellationToken ct = default);
    Task<Result> LogoutAsync(LogoutRequestDto request, CancellationToken ct = default);
    Task<GenericResult<ForgotPasswordResponseDto>> ForgotPasswordAsync(ForgotPasswordRequestDto request, CancellationToken ct = default, string? requestOrigin = null);
    Task<Result> ResetPasswordAsync(ResetPasswordRequestDto request, CancellationToken ct = default);
    Task<Result> ChangePasswordAsync(ChangePasswordRequestDto request, CancellationToken ct = default);
    Task<GenericResult<CurrentUserProfileDto>> GetMeAsync(CancellationToken ct = default);
}
