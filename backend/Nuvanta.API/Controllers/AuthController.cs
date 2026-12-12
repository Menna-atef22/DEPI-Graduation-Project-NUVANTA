using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nuvanta.API.Extensions;
using Nuvanta.Application.DTOs.Auth;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>Sign-in, token refresh, sign-out and password handling. Public endpoints are rate limited.</summary>
[ApiController]
[Route("api/auth")]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    /// <summary>Creates the controller with the services it uses.</summary>
    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    /// <summary>Registers a new account (only when self-registration is turned on).</summary>
    /// <remarks>Route: <c>POST /api/auth/register</c>. Public (no sign-in needed).</remarks>
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.AuthRateLimitPolicy)]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterRequestDto request, CancellationToken ct)
    {
        var deviceInfo = Request.Headers.UserAgent.ToString();
        var result = await _authService.RegisterAsync(request, deviceInfo, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(result.Value);
    }

    /// <summary>Signs in and returns an access token and a refresh token.</summary>
    /// <remarks>Route: <c>POST /api/auth/login</c>. Public (no sign-in needed).</remarks>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.AuthRateLimitPolicy)]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginRequestDto request, CancellationToken ct)
    {
        var deviceInfo = Request.Headers.UserAgent.ToString();
        var result = await _authService.LoginAsync(request, deviceInfo, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(result.Value);
    }

    /// <summary>Exchanges a refresh token for a new token pair.</summary>
    /// <remarks>Route: <c>POST /api/auth/refresh</c>. Public (no sign-in needed).</remarks>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.AuthRateLimitPolicy)]
    public async Task<ActionResult<AuthResponseDto>> Refresh([FromBody] RefreshTokenRequestDto request, CancellationToken ct)
    {
        var deviceInfo = Request.Headers.UserAgent.ToString();
        var result = await _authService.RefreshAsync(request, deviceInfo, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(result.Value);
    }

    /// <summary>Revokes a refresh token.</summary>
    /// <remarks>Route: <c>POST /api/auth/logout</c>. Public (no sign-in needed).</remarks>
    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] LogoutRequestDto? request, CancellationToken ct)
    {
        await _authService.LogoutAsync(request ?? new LogoutRequestDto(), ct);
        return Ok(new { message = "Logged out successfully." });
    }

    /// <summary>Starts a password reset. The answer is the same whether or not the address exists.</summary>
    /// <remarks>Route: <c>POST /api/auth/forgot-password</c>. Public (no sign-in needed).</remarks>
    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.AuthRateLimitPolicy)]
    public async Task<ActionResult<ForgotPasswordResponseDto>> ForgotPassword([FromBody] ForgotPasswordRequestDto request, CancellationToken ct)
    {
        var result = await _authService.ForgotPasswordAsync(request, ct, Request.Headers.Origin.ToString());
        return Ok(result.Value);
    }

    /// <summary>Sets a new password with a single-use reset token.</summary>
    /// <remarks>Route: <c>POST /api/auth/reset-password</c>. Public (no sign-in needed).</remarks>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [EnableRateLimiting(AuthenticationExtensions.AuthRateLimitPolicy)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequestDto request, CancellationToken ct)
    {
        var result = await _authService.ResetPasswordAsync(request, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(new { message = "Password has been reset successfully." });
    }

    /// <summary>Changes the password of the signed-in user.</summary>
    /// <remarks>Route: <c>POST /api/auth/change-password</c>. Requires a signed-in user.</remarks>
    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequestDto request, CancellationToken ct)
    {
        var result = await _authService.ChangePasswordAsync(request, ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(new { message = "Password changed successfully." });
    }

    /// <summary>Gets the profile, roles and permissions of the signed-in user.</summary>
    /// <remarks>Route: <c>GET /api/auth/me</c>. Requires a signed-in user.</remarks>
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<CurrentUserProfileDto>> Me(CancellationToken ct)
    {
        var result = await _authService.GetMeAsync(ct);
        if (!result.IsSuccess)
            return ToProblem(result.ErrorCode, result.Error);

        return Ok(result.Value);
    }

    private ActionResult ToProblem(string? code, string? detail)
    {
        var status = code switch
        {
            "INVALID_CREDENTIALS" or "UNAUTHORIZED" or "INVALID_REFRESH_TOKEN" or "REFRESH_TOKEN_EXPIRED" or "TOKEN_REUSE_DETECTED" or "INVALID_CURRENT_PASSWORD" => StatusCodes.Status401Unauthorized,
            "ACCOUNT_INACTIVE" or "REGISTRATION_DISABLED" => StatusCodes.Status403Forbidden,
            "ACCOUNT_LOCKED" => StatusCodes.Status423Locked,
            "EMAIL_IN_USE" => StatusCodes.Status409Conflict,
            "NOT_FOUND" => StatusCodes.Status404NotFound,
            _ => StatusCodes.Status400BadRequest
        };

        var problem = new ProblemDetails
        {
            Status = status,
            Title = status switch
            {
                401 => "Unauthorized",
                403 => "Forbidden",
                404 => "Not Found",
                409 => "Conflict",
                423 => "Locked",
                _ => "Bad Request"
            },
            Detail = detail
        };
        problem.Extensions["code"] = code ?? "AUTH_ERROR";
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;

        return StatusCode(status, problem);
    }
}
