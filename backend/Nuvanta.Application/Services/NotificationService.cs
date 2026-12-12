using Microsoft.Extensions.Logging;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;
using Nuvanta.Domain.Entities;
using Nuvanta.Domain.Interfaces;

namespace Nuvanta.Application.Services;

/// <summary>Creates and reads in-app notifications.</summary>
public sealed class NotificationService : INotificationService
{
    private readonly IUnitOfWork _uow;
    private readonly ICurrentUserService _currentUser;
    private readonly ILogger<NotificationService> _logger;

    /// <summary>Creates the service with the dependencies it needs.</summary>
    public NotificationService(IUnitOfWork uow, ICurrentUserService currentUser, ILogger<NotificationService> logger)
    {
        _uow = uow;
        _currentUser = currentUser;
        _logger = logger;
    }

    private int UserId => _currentUser.UserId ?? throw new InvalidOperationException("No user in token.");

    /// <inheritdoc />
    public async Task NotifyAsync(int companyId, IEnumerable<int> userIds, string type, string title, string message,
        string? entityType, int? entityId, CancellationToken ct = default)
    {
        try
        {
            // never notify the person who just did the action
            var recipients = userIds.Distinct().Where(id => id != _currentUser.UserId).ToList();
            if (recipients.Count == 0) return;

            var now = DateTime.UtcNow;
            foreach (var userId in recipients)
            {
                await _uow.Repository<Notification>().AddAsync(new Notification
                {
                    CompanyID = companyId,
                    UserID = userId,
                    NotificationType = type,
                    Title = Trim(title, 200),
                    Message = Trim(message, 1000),
                    EntityType = entityType,
                    EntityID = entityId,
                    CreatedAt = now
                }, ct);
            }
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Could not create {Type} notification for {EntityType} {EntityId}", type, entityType, entityId);
        }
    }

    /// <inheritdoc />
    public async Task<PagedResult<NotificationDto>> GetMineAsync(bool unreadOnly, int page, int pageSize, CancellationToken ct = default)
    {
        var userId = UserId;
        var result = await _uow.Repository<Notification>().GetPageAsync(
            n => n.UserID == userId && (!unreadOnly || !n.IsRead),
            q => q.OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.NotificationID), page, pageSize, ct);
        return new PagedResult<NotificationDto>(page, pageSize, result.TotalCount, result.Items.Select(ToDto).ToList());
    }

    /// <inheritdoc />
    public Task<int> CountUnreadAsync(CancellationToken ct = default)
    {
        var userId = UserId;
        return _uow.Repository<Notification>().CountAsync(n => n.UserID == userId && !n.IsRead, ct);
    }

    /// <inheritdoc />
    public async Task<Result> MarkReadAsync(int id, CancellationToken ct = default)
    {
        var notification = await _uow.Repository<Notification>().GetByIdAsync(id, ct);
        // someone else's notification looks exactly like a missing one
        if (notification is null || notification.UserID != UserId)
            return new Result(false, "Notification not found.", "NOT_FOUND");

        if (!notification.IsRead)
        {
            notification.IsRead = true;
            notification.ReadAt = DateTime.UtcNow;
            await _uow.SaveChangesAsync(ct);
        }
        return new Result(true, null, null);
    }

    private static string Trim(string value, int max) => value.Length <= max ? value : value[..max];

    private static NotificationDto ToDto(Notification n) => new(
        n.NotificationID, n.NotificationType, n.Title, n.Message, n.EntityType, n.EntityID, n.IsRead, n.CreatedAt, n.ReadAt);
}
