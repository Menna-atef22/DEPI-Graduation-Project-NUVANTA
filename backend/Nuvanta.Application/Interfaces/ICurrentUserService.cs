namespace Nuvanta.Application.Interfaces;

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
