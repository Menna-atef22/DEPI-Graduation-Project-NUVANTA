#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>The link that gives a <see cref="User"/> a <see cref="Role"/>.</summary>
public class UserRole
{
    public int UserID { get; set; }
    public int RoleID { get; set; }
    public DateTime? AssignedAt { get; set; }

    public User User { get; set; } = null!;
    public Role Role { get; set; } = null!;
}
