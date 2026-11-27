namespace Ijevo.Application.DTOs.Notifications;

public record NotificationDto(
    Guid Id,
    string Title,
    string Message,
    DateTime Timestamp,
    bool IsRead,
    string Type,            // 'transfer', 'card', 'referral', 'security', 'rate'
    string? Route,          // '/activity', '/cards', '/referrals'
    string Channel,         // 'InApp', 'Push', 'Email', 'Sms', 'WhatsApp'
    string? MetadataJson
);

public record EnqueueNotificationRequestDto(
    Guid? UserId,
    string Channel,
    string Category,
    string Target,
    string Title,
    string Body,
    string? Route = null,
    string? MetadataJson = null
);
