using Ijevo.Domain.Enums;

namespace Ijevo.Application.DTOs.Referrals;

public record ReferralFriendDto(
    Guid Id,
    string FriendName,
    string FriendEmailMasked,
    ReferralStatus Status,
    decimal RewardAmountGbp,
    DateTime CreatedAtUtc,
    DateTime? RewardedAtUtc
);

public record ReferralDashboardDto(
    string ReferralCode,
    string ShareUrl,
    decimal TotalEarnedGbp,
    int FriendsJoinedCount,
    int FriendsRewardedCount,
    decimal RewardPerReferralGbp,
    decimal FriendDiscountGbp,
    List<ReferralFriendDto> ReferredFriends
);

public record ValidateReferralCodeResponseDto(
    bool IsValid,
    string? ReferrerName,
    decimal DiscountAmountGbp,
    string Message
);
