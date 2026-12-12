#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Interfaces;

/// <summary>The identity of the signed-in user, read from the JWT. The user id, company, branch and department always come from here and never from the request body or query string.</summary>
public interface ICurrentUserService
{
    int? UserId { get; }
    int? CompanyId { get; }
    int? BranchId { get; }
    int? DepartmentId { get; }
    string? Email { get; }
    IReadOnlyList<string> Roles { get; }
    IReadOnlyList<string> Permissions { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    string? CorrelationId { get; }
}
