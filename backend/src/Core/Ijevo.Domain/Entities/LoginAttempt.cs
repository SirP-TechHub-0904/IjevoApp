namespace Ijevo.Domain.Entities;

public class LoginAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public Guid? UserId { get; set; }
    public string AttemptedEmail { get; set; } = string.Empty;
    public bool IsSuccess { get; set; }
    
    // FailureReason examples: "InvalidCredentials", "UserNotFound", "AccountLocked", "AccountSuspended", "LockoutTriggered", "SuspensionTriggered"
    public string? FailureReason { get; set; }
    
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
}
