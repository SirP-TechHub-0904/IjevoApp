using Ijevo.Application.DTOs.Referrals;

namespace Ijevo.Application.Interfaces;

public interface IReferralService
{
    Task<ReferralDashboardDto> GetUserReferralDashboardAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ValidateReferralCodeResponseDto> ValidateReferralCodeAsync(string referralCode, CancellationToken cancellationToken = default);
    Task<bool> ProcessReferralRewardForTransferAsync(Guid transferId, CancellationToken cancellationToken = default);
    Task<string> GenerateUniqueReferralCodeAsync(CancellationToken cancellationToken = default);
}
