using Nuvanta.Application.DTOs;
using Nuvanta.Application.Services;

namespace Nuvanta.Application.Interfaces;

public record NotificationDto(
    int NotificationID, string NotificationType, string Title, string Message,
    string? EntityType, int? EntityID, bool IsRead, DateTime CreatedAt, DateTime? ReadAt);

public interface INotificationService
{
    /// <summary>
    /// Creates one notification per recipient. Never throws: a notification problem must not fail the business
    /// action that triggered it, so call it as the last step after the action has been saved.
    /// </summary>
    Task NotifyAsync(int companyId, IEnumerable<int> userIds, string type, string title, string message,
        string? entityType, int? entityId, CancellationToken ct = default);

    Task<PagedResult<NotificationDto>> GetMineAsync(bool unreadOnly, int page, int pageSize, CancellationToken ct = default);
    Task<int> CountUnreadAsync(CancellationToken ct = default);
    Task<Result> MarkReadAsync(int id, CancellationToken ct = default);
}
