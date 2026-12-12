#pragma warning disable CS1591 // property names are self-describing; the type itself is documented
namespace Nuvanta.Domain.Entities;

/// <summary>An in-app message for one user, for example a pending approval or a failed payment, with a read flag.</summary>
public class Notification
{
    public int NotificationID { get; set; }
    public int CompanyID { get; set; }
    public int UserID { get; set; }
    public string NotificationType { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public int? EntityID { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }

    public Company Company { get; set; } = null!;
    public User User { get; set; } = null!;
}
