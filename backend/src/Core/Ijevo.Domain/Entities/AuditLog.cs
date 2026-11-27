namespace Ijevo.Domain.Entities;

public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public string EntityName { get; set; } = string.Empty;     // "User", "Wallet", "Transfer", "Recipient"
    public string EntityId { get; set; } = string.Empty;       // Primary key of modified entity
    public string Action { get; set; } = string.Empty;         // "Insert", "Update", "Delete"
    
    public Guid? UserId { get; set; }                          // User/Admin ID who triggered the change
    public string? UserEmail { get; set; }
    public string? IpAddress { get; set; }
    
    // Differential Delta JSON: only stores properties that actually changed
    // Example: { "Balance": { "old": 150.00, "new": 250.00 } }
    public string? ChangesJson { get; set; }
    
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
