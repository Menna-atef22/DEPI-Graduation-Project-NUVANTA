#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>A job role in the hierarchy (for example CFO or Accountant). It carries a level, an optional parent role it reports to, and a set of permissions.</summary>
public class Role
{
    public int RoleID { get; set; }
    public int? CompanyID { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public byte? HierarchyLevel { get; set; }
    public int? ReportsToRoleID { get; set; }
    public bool IsTechnicalOnly { get; set; }
    public string? DataScope { get; set; }

    public Company? Company { get; set; }
    public Role? ReportsToRole { get; set; }

    public ICollection<Role> SubordinateRoles { get; set; } = new List<Role>();
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    public ICollection<RolePermission> RolePermissions { get; set; } = new List<RolePermission>();
    public ICollection<ApprovalStep> ApprovalSteps { get; set; } = new List<ApprovalStep>();
}
