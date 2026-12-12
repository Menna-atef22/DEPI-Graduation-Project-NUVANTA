#pragma warning disable CS1591 // property names are self-describing; the types are documented
namespace Nuvanta.Application.Common.Security;

/// <summary>Names of the custom claims placed in the JWT access token (company, branch, department and permissions).</summary>
public static class NuvantaClaimTypes
{
    public const string UserId = "uid";
    public const string CompanyId = "company_id";
    public const string BranchId = "branch_id";
    public const string DepartmentId = "department_id";
    public const string Permission = "permission";
}
