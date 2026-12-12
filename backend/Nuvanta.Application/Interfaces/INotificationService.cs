using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

/// <summary>A notification as shown to its owner.</summary>
public record NotificationDto(
    int NotificationID, string NotificationType, string Title, string Message,
    string? EntityType, int? EntityID, bool IsRead, DateTime CreatedAt, DateTime? ReadAt);

/// <summary>In-app notifications. Creating one never makes the business action fail; delivery errors are logged and ignored.</summary>
public interface INotificationService
{
    /// <summary>
    /// Creates one notification per recipient. Never throws: a notification problem must not fail the business
    /// action that triggered it, so call it as the last step after the action has been saved.
    /// </summary>
    Task NotifyAsync(int companyId, IEnumerable<int> userIds, string type, string title, string message,
        string? entityType, int? entityId, CancellationToken ct = default);

    /// <summary>
    /// Lists the notifications of the signed-in user, optionally only the unread ones.
    /// </summary>
    /// <returns>One page.</returns>
    Task<PagedResult<NotificationDto>> GetMineAsync(bool unreadOnly, int page, int pageSize, CancellationToken ct = default);
    /// <summary>
    /// Counts the unread notifications of the signed-in user.
    /// </summary>
    /// <returns>The count.</returns>
    Task<int> CountUnreadAsync(CancellationToken ct = default);
    /// <summary>
    /// Marks one of the user own notifications as read.
    /// </summary>
    /// <returns>Success or a failure.</returns>
    Task<Result> MarkReadAsync(int id, CancellationToken ct = default);
}
