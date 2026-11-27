using System.Security.Claims;
using Ijevo.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ijevo.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    private Guid GetUserId()
    {
        var idClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;
        return Guid.TryParse(idClaim, out var id) ? id : Guid.Empty;
    }

    /// <summary>
    /// Gets notifications for the user, with optional filters by type (transfer, security, wallet, etc.), channel, or unread status.
    /// Admins can pass an explicit userId to inspect another customer's notifications.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetNotifications(
        [FromQuery] string? type = null,
        [FromQuery] string? channel = null,
        [FromQuery] bool unreadOnly = false,
        [FromQuery] Guid? userId = null,
        CancellationToken cancellationToken = default)
    {
        var currentUserId = GetUserId();
        if (currentUserId == Guid.Empty) return Unauthorized();

        var targetUserId = currentUserId;

        // If an explicit userId is requested, check if caller is an Admin
        if (userId.HasValue && userId.Value != currentUserId)
        {
            var role = User.FindFirst(ClaimTypes.Role)?.Value ?? string.Empty;
            if (role != "Admin" && role != "ComplianceOfficer")
            {
                return Forbid();
            }
            targetUserId = userId.Value;
        }

        var notifications = await _notificationService.GetUserNotificationsAsync(targetUserId, type, channel, unreadOnly, cancellationToken);
        return Ok(notifications);
    }

    /// <summary>
    /// Gets count of unread in-app notifications for badges.
    /// </summary>
    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var count = await _notificationService.GetUnreadCountAsync(userId, cancellationToken);
        return Ok(new { unreadCount = count });
    }

    /// <summary>
    /// Marks a notification as read.
    /// </summary>
    [HttpPut("{id:guid}/read")]
    public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        var success = await _notificationService.MarkAsReadAsync(userId, id, cancellationToken);
        if (!success) return NotFound(new { message = "Notification not found." });

        return Ok(new { message = "Notification marked as read." });
    }

    /// <summary>
    /// Marks all unread notifications as read.
    /// </summary>
    [HttpPut("read-all")]
    public async Task<IActionResult> MarkAllAsRead(CancellationToken cancellationToken)
    {
        var userId = GetUserId();
        if (userId == Guid.Empty) return Unauthorized();

        await _notificationService.MarkAllAsReadAsync(userId, cancellationToken);
        return Ok(new { message = "All notifications marked as read." });
    }
}
