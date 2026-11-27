using Ijevo.Domain.Enums;

namespace Ijevo.Domain.Entities;

public class OtpCode
{
    public Guid Id { get; set; } = Guid.NewGuid();
    
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;

    public string CodeHash { get; set; } = string.Empty;
    public OtpPurpose Purpose { get; set; }
    public string Target { get; set; } = string.Empty; // Email or phone number sent to
    
    public int Attempts { get; set; } = 0;
    public bool IsUsed { get; set; } = false;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
