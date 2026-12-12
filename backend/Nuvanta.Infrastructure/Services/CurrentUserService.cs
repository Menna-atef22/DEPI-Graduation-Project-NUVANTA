using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.Infrastructure.Services;

/// <summary>Reads the signed-in user from the claims of the current HTTP request.</summary>
public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Creates the service.
    /// </summary>
    /// <param name="httpContextAccessor">Access to the current HTTP request.</param>
    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    /// <inheritdoc />
    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    /// <inheritdoc />
    public string? CorrelationId => _httpContextAccessor.HttpContext?.TraceIdentifier;

    /// <inheritdoc />
    public int? UserId => ParseIntClaim(NuvantaClaimTypes.UserId) ?? ParseIntClaim(ClaimTypes.NameIdentifier);

    /// <inheritdoc />
    public int? CompanyId => ParseIntClaim(NuvantaClaimTypes.CompanyId);

    /// <inheritdoc />
    public int? BranchId => ParseIntClaim(NuvantaClaimTypes.BranchId);

    /// <inheritdoc />
    public int? DepartmentId => ParseIntClaim(NuvantaClaimTypes.DepartmentId);

    /// <inheritdoc />
    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue("email");

    /// <inheritdoc />
    public IReadOnlyList<string> Roles => Principal?
        .FindAll(ClaimTypes.Role)
        .Select(c => c.Value)
        .Distinct()
        .ToList() ?? new List<string>();

    /// <inheritdoc />
    public IReadOnlyList<string> Permissions => Principal?
        .FindAll(NuvantaClaimTypes.Permission)
        .Select(c => c.Value)
        .Distinct()
        .ToList() ?? new List<string>();

    private int? ParseIntClaim(string claimType)
    {
        var raw = Principal?.FindFirstValue(claimType);
        return int.TryParse(raw, out var parsed) ? parsed : null;
    }
}
