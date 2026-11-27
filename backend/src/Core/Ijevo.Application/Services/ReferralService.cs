using System.Security.Cryptography;
using Ijevo.Application.DTOs.Referrals;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class ReferralService : IReferralService
{
    private readonly IApplicationDbContext _context;
    private readonly INotificationService _notificationService;
    private readonly ILogger<ReferralService> _logger;

    private const decimal DefaultRewardAmountGbp = 20.00m;
    private const decimal DefaultFriendDiscountGbp = 5.00m;
    private const decimal MinimumQualifiedTransferAmountGbp = 50.00m;

    public ReferralService(
        IApplicationDbContext context,
        INotificationService notificationService,
        ILogger<ReferralService> logger)
    {
        _context = context;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<ReferralDashboardDto> GetUserReferralDashboardAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        // If user does not have a referral code yet (e.g. legacy account), generate one now
        if (string.IsNullOrWhiteSpace(user.ReferralCode))
        {
            user.ReferralCode = await GenerateUniqueReferralCodeAsync(cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }

        var referrals = await _context.Referrals
            .Include(r => r.ReferredUser)
            .Where(r => r.ReferrerId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        var friendDtos = referrals.Select(r => new ReferralFriendDto(
            r.Id,
            $"{r.ReferredUser.FirstName} {r.ReferredUser.LastName}".Trim(),
            MaskEmail(r.ReferredUser.Email),
            r.Status,
            r.RewardAmountGbp,
            r.CreatedAtUtc,
            r.RewardedAtUtc
        )).ToList();

        var shareUrl = $"https://ijevo.com/join?ref={user.ReferralCode}";

        return new ReferralDashboardDto(
            ReferralCode: user.ReferralCode,
            ShareUrl: shareUrl,
            TotalEarnedGbp: user.ReferralEarningsGbp,
            FriendsJoinedCount: referrals.Count,
            FriendsRewardedCount: referrals.Count(r => r.Status == ReferralStatus.Rewarded),
            RewardPerReferralGbp: DefaultRewardAmountGbp,
            FriendDiscountGbp: DefaultFriendDiscountGbp,
            ReferredFriends: friendDtos
        );
    }

    public async Task<ValidateReferralCodeResponseDto> ValidateReferralCodeAsync(
        string referralCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(referralCode))
        {
            return new ValidateReferralCodeResponseDto(false, null, 0m, "Referral code cannot be empty.");
        }

        var normalizedCode = referralCode.Trim().ToUpperInvariant();
        var referrer = await _context.Users
            .FirstOrDefaultAsync(u => u.ReferralCode == normalizedCode, cancellationToken);

        if (referrer == null)
        {
            return new ValidateReferralCodeResponseDto(false, null, 0m, "Invalid or expired referral code.");
        }

        var referrerName = $"{referrer.FirstName} {referrer.LastName}".Trim();
        if (string.IsNullOrEmpty(referrerName))
            referrerName = "A friend";

        return new ValidateReferralCodeResponseDto(
            IsValid: true,
            ReferrerName: referrerName,
            DiscountAmountGbp: DefaultFriendDiscountGbp,
            Message: $"Code valid! You'll get £{DefaultFriendDiscountGbp:N2} discount on your first transfer from {referrerName}."
        );
    }

    public async Task<string> GenerateUniqueReferralCodeAsync(CancellationToken cancellationToken = default)
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // No ambiguous chars: 0, O, 1, I
        for (int attempt = 0; attempt < 10; attempt++)
        {
            var randomBytes = RandomNumberGenerator.GetBytes(5);
            var result = new char[5];
            for (int i = 0; i < 5; i++)
            {
                result[i] = chars[randomBytes[i] % chars.Length];
            }

            var candidate = $"IJE{new string(result)}";
            var exists = await _context.Users.AnyAsync(u => u.ReferralCode == candidate, cancellationToken);
            if (!exists)
            {
                return candidate;
            }
        }

        return $"IJE{Guid.NewGuid().ToString("N")[..5].ToUpperInvariant()}";
    }

    public async Task<bool> ProcessReferralRewardForTransferAsync(
        Guid transferId,
        CancellationToken cancellationToken = default)
    {
        var transfer = await _context.Transfers
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.Id == transferId, cancellationToken);

        if (transfer == null)
        {
            _logger.LogWarning("ProcessReferralReward: Transfer {TransferId} not found.", transferId);
            return false;
        }

        // Check transfer amount threshold (>= £50)
        // If send currency is not GBP, we check if SendAmount >= 50 or estimate GBP equivalent
        var isQualifiedAmount = transfer.SendCurrency == "GBP"
            ? transfer.SendAmount >= MinimumQualifiedTransferAmountGbp
            : transfer.GrossProfitGbp > 0 || transfer.SendAmount >= MinimumQualifiedTransferAmountGbp;

        if (!isQualifiedAmount)
        {
            _logger.LogInformation("Transfer {TransferId} does not meet the £50 referral qualification threshold.", transferId);
            return false;
        }

        // Check if sender has a pending referral record
        var referral = await _context.Referrals
            .Include(r => r.Referrer)
            .Include(r => r.ReferredUser)
            .FirstOrDefaultAsync(r => r.ReferredUserId == transfer.UserId && r.Status == ReferralStatus.PendingFirstTransfer, cancellationToken);

        if (referral == null)
        {
            // Not a referred user or already rewarded
            return false;
        }

        // Verify this is the user's first qualifying transfer
        var previousCompletedTransfers = await _context.Transfers
            .CountAsync(t => t.UserId == transfer.UserId
                && t.Id != transfer.Id
                && (t.Status == TransferStatus.Completed || t.Status == TransferStatus.PaymentReceived || t.Status == TransferStatus.Disbursing),
                cancellationToken);

        if (previousCompletedTransfers > 0)
        {
            _logger.LogInformation("User {UserId} already had prior completed transfers. Referral bonus not unlocked.", transfer.UserId);
            return false;
        }

        // Unlock Reward!
        referral.Status = ReferralStatus.Rewarded;
        referral.RewardedAtUtc = DateTime.UtcNow;
        referral.QualifiedTransferId = transfer.Id;

        // Credit referrer's GBP wallet
        var referrer = referral.Referrer;
        referrer.ReferralEarningsGbp += referral.RewardAmountGbp;

        var referrerWallet = await _context.Wallets
            .FirstOrDefaultAsync(w => w.UserId == referrer.Id && w.Currency == "GBP" && w.IsActive, cancellationToken);

        if (referrerWallet == null)
        {
            referrerWallet = new Wallet
            {
                Id = Guid.NewGuid(),
                UserId = referrer.Id,
                Currency = "GBP",
                Balance = 0m,
                LockedBalance = 0m,
                IsActive = true,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _context.Wallets.Add(referrerWallet);
        }

        var balanceBefore = referrerWallet.Balance;
        referrerWallet.Balance += referral.RewardAmountGbp;
        referrerWallet.UpdatedAtUtc = DateTime.UtcNow;

        var txn = new WalletTransaction
        {
            Id = Guid.NewGuid(),
            WalletId = referrerWallet.Id,
            Reference = $"REF-REWARD-{referral.Id:N}"[..20].ToUpperInvariant(),
            Type = WalletTransactionType.Deposit,
            Amount = referral.RewardAmountGbp,
            BalanceBefore = balanceBefore,
            BalanceAfter = referrerWallet.Balance,
            Description = $"Referral Reward: {referral.ReferredUser.FirstName} {referral.ReferredUser.LastName}",
            CreatedAtUtc = DateTime.UtcNow
        };
        _context.WalletTransactions.Add(txn);

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Referral reward of £{Amount} successfully credited to referrer {ReferrerId} for transfer {TransferId}.",
            referral.RewardAmountGbp, referrer.Id, transfer.Id);

        // Notify Referrer (In-App & Push Notification)
        var friendName = $"{referral.ReferredUser.FirstName} {referral.ReferredUser.LastName}".Trim();
        var rewardTitle = "🎉 You Earned £20!";
        var rewardBody = $"Your friend {friendName} made their first transfer of £50 or more. £20.00 has been credited directly to your GBP wallet!";
        var metadataJson = "{\"deepLink\":\"/referrals\",\"type\":\"referral_reward\",\"amount\":20.00}";

        try
        {
            await _notificationService.EnqueueAsync(
                referrer.Id,
                NotificationChannel.InApp,
                NotificationCategory.Wallet,
                referrer.Email,
                rewardTitle,
                rewardBody,
                metadataJson,
                cancellationToken
            );

            await _notificationService.EnqueueAsync(
                referrer.Id,
                NotificationChannel.Push,
                NotificationCategory.Wallet,
                referrer.Email,
                rewardTitle,
                rewardBody,
                metadataJson,
                cancellationToken
            );

            await _notificationService.EnqueueEmailAsync(
                referrer.Id,
                NotificationCategory.Wallet,
                referrer.Email,
                rewardTitle,
                $"<p>Dear {referrer.FirstName},</p><p>{rewardBody}</p><p>Keep inviting friends to earn £20 for each one who sends money with Ijevo!</p>",
                metadataJson,
                cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send referral reward notification to {Email}", referrer.Email);
        }

        return true;
    }

    private static string MaskEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
            return "friend@***";

        var parts = email.Split('@');
        var name = parts[0];
        var domain = parts[1];

        var visibleLength = Math.Min(2, name.Length);
        var maskedName = name[..visibleLength] + new string('*', Math.Max(1, name.Length - visibleLength));
        return $"{maskedName}@{domain}";
    }
}
