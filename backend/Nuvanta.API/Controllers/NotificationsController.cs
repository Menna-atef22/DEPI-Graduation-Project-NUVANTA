using Microsoft.AspNetCore.Mvc;
using Nuvanta.Application.DTOs;
using Nuvanta.Application.Interfaces;

namespace Nuvanta.API.Controllers;

/// <summary>A user's own notifications. No permission is needed beyond being signed in: scope is "own".</summary>
[Route("api/v1/notifications")]
public class NotificationsController : ApiControllerBase
{
    private readonly INotificationService _notifications;
    /// <summary>Creates the controller with the services it uses.</summary>
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    /// <summary>Lists the notifications of the signed-in user, optionally only the unread ones.</summary>
    /// <remarks>Route: <c>GET /api/v1/notifications</c>. Requires a signed-in user.</remarks>
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> GetMine(
        [FromQuery] bool unreadOnly = false, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken ct = default)
    {
        if (page < 1 || pageSize < 1 || pageSize > 100)
            return BadRequest("page must be >= 1 and pageSize must be between 1 and 100.");
        return Ok(await _notifications.GetMineAsync(unreadOnly, page, pageSize, ct));
    }

    /// <summary>Counts the unread notifications of the signed-in user.</summary>
    /// <remarks>Route: <c>GET /api/v1/notifications/unread-count</c>. Requires a signed-in user.</remarks>
    [HttpGet("unread-count")]
    public async Task<ActionResult<object>> UnreadCount(CancellationToken ct)
        => Ok(new { count = await _notifications.CountUnreadAsync(ct) });

    /// <summary>Marks one notification as read.</summary>
    /// <remarks>Route: <c>POST /api/v1/notifications/{id:int}/read</c>. Requires a signed-in user.</remarks>
    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        var result = await _notifications.MarkReadAsync(id, ct);
        return result.IsSuccess ? NoContent() : ToError(result.ErrorCode!, result.Error!);
    }
}
