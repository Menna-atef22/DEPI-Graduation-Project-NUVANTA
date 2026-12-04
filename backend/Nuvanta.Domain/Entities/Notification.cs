namespace Nuvanta.Domain.Entities;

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
