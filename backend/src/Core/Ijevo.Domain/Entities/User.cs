using Ijevo.Domain.Enums;

namespace Ijevo.Domain.Entities;

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");
    
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    
    // PII - Encrypted in database
    public string PhoneNumber { get; set; } = string.Empty;
    public string? IdentificationNumber { get; set; }

    public KycStatus KycStatus { get; set; } = KycStatus.Unverified;
    public UserRole Role { get; set; } = UserRole.User;
    public string CountryOfResidence { get; set; } = "GB"; // e.g. GB, US, CA

    public bool IsEmailConfirmed { get; set; } = false;
    public bool IsPhoneNumberConfirmed { get; set; } = false;
    public bool TwoFactorEnabled { get; set; } = false;

    // Brute-force lockout & security suspension
    public DateTimeOffset? LockoutEndUtc { get; set; }
    public int AccessFailedCount { get; set; } = 0;
    public int LockoutCount { get; set; } = 0;
    public bool IsSuspended { get; set; } = false;
    public DateTime? SuspendedAtUtc { get; set; }
    public string? SuspensionReason { get; set; }

    // Transaction PIN & Security (Wallet Debits & Payouts)
    public string? TransactionPinHash { get; set; }
    public int PinFailedAttempts { get; set; } = 0;
    public DateTimeOffset? PinLockoutEndUtc { get; set; }
    public bool HasTransactionPin => !string.IsNullOrEmpty(TransactionPinHash);

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }

    // Fintech Soft Delete (GDPR Anonymization)
    public bool IsDeleted { get; set; } = false;
    public DateTime? DeletedAtUtc { get; set; }
    public string? DeletionReason { get; set; }

    // Referral Program
    public string ReferralCode { get; set; } = string.Empty;
    public Guid? ReferredByUserId { get; set; }
    public User? ReferredByUser { get; set; }
    public decimal ReferralEarningsGbp { get; set; } = 0m;

    public ICollection<Wallet> Wallets { get; set; } = new List<Wallet>();
    public ICollection<Recipient> Recipients { get; set; } = new List<Recipient>();
    public ICollection<Transfer> Transfers { get; set; } = new List<Transfer>();
    public ICollection<LinkedBankAccount> LinkedBankAccounts { get; set; } = new List<LinkedBankAccount>();
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<OtpCode> OtpCodes { get; set; } = new List<OtpCode>();
    public ICollection<Referral> ReferralsGiven { get; set; } = new List<Referral>();
    public Referral? ReferralReceived { get; set; }
}
