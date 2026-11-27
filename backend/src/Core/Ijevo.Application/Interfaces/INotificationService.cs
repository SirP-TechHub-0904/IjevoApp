using Ijevo.Application.DTOs.Notifications;
using Ijevo.Domain.Enums;

namespace Ijevo.Application.Interfaces;

public interface INotificationService
{
    Task EnqueueAsync(
        Guid? userId,
        NotificationChannel channel,
        NotificationCategory category,
        string target,
        string title,
        string body,
        string? metadataJson = null,
        CancellationToken cancellationToken = default);

    Task EnqueueOtpAsync(
        Guid? userId,
        string email,
        string? phoneNumber,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default);

    Task EnqueueEmailAsync(
        Guid? userId,
        NotificationCategory category,
        string toEmail,
        string subject,
        string body,
        string? metadataJson = null,
        CancellationToken cancellationToken = default);

    Task<List<NotificationDto>> GetUserNotificationsAsync(
        Guid userId,
        string? type = null,
        string? channel = null,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAsReadAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<bool> MarkAllAsReadAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
