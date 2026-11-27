namespace Ijevo.Domain.Enums;

public enum NotificationCategory
{
    Security = 1,      // OTP, Login alerts, Password resets
    Transfer = 2,      // Transfer sent, payout completed
    Wallet = 3,        // Deposit credited, conversion
    Compliance = 4,    // KYC approved/rejected
    Marketing = 5      // Promo rates, referral bonus
}
