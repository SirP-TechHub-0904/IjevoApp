using Ijevo.Domain.Enums;

namespace Ijevo.Domain.Entities;

public class Referral
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ReferrerId { get; set; }
    public User Referrer { get; set; } = null!;

    public Guid ReferredUserId { get; set; }
    public User ReferredUser { get; set; } = null!;

    public ReferralStatus Status { get; set; } = ReferralStatus.PendingFirstTransfer;
    public decimal RewardAmountGbp { get; set; } = 20.00m;
    public decimal FriendDiscountGbp { get; set; } = 5.00m;

    public Guid? QualifiedTransferId { get; set; }
    public Transfer? QualifiedTransfer { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? RewardedAtUtc { get; set; }
}
