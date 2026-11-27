using Ijevo.Domain.Enums;

namespace Ijevo.Domain.Entities;

public class NotificationMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public Guid? UserId { get; set; }
    public User? User { get; set; }

    public NotificationChannel Channel { get; set; }
    public NotificationCategory Category { get; set; }
    
    // Target address: Email address, Phone number, or Device Token
    public string Target { get; set; } = string.Empty;
    
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    
    // Deep-linking metadata (e.g. { "route": "/activity", "transferId": "..." })
    public string? MetadataJson { get; set; }
    
    public NotificationStatus Status { get; set; } = NotificationStatus.Queued;
    public int RetryCount { get; set; } = 0;
    public string? LastError { get; set; }

    // In-App Notification state
    public bool IsRead { get; set; } = false;
    public DateTime? ReadAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? SentAtUtc { get; set; }
}
