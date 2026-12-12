#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The link that grants a <see cref="Permission"/> to a <see cref="Role"/>.</summary>
public class RolePermission
{
    public int RoleID { get; set; }
    public int PermissionID { get; set; }

    public Role Role { get; set; } = null!;
    public Permission Permission { get; set; } = null!;
}
