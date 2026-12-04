using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Nuvanta.Application.Common.Security;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.Infrastructure.Services;

public sealed class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? Principal => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public string? IpAddress => _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? CorrelationId => _httpContextAccessor.HttpContext?.TraceIdentifier;

    public int? UserId => ParseIntClaim(NuvantaClaimTypes.UserId) ?? ParseIntClaim(ClaimTypes.NameIdentifier);

    public int? CompanyId => ParseIntClaim(NuvantaClaimTypes.CompanyId);

    public int? BranchId => ParseIntClaim(NuvantaClaimTypes.BranchId);

    public int? DepartmentId => ParseIntClaim(NuvantaClaimTypes.DepartmentId);

    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email) ?? Principal?.FindFirstValue("email");

    public IReadOnlyList<string> Roles => Principal?
        .FindAll(ClaimTypes.Role)
        .Select(c => c.Value)
        .Distinct()
        .ToList() ?? new List<string>();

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
