using Ijevo.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ijevo.Application.Interfaces;

public interface IApplicationDbContext
{
    DbSet<User> Users { get; }
    DbSet<OtpCode> OtpCodes { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    DbSet<Recipient> Recipients { get; }
    DbSet<Quote> Quotes { get; }
    DbSet<Transfer> Transfers { get; }
    DbSet<Wallet> Wallets { get; }
    DbSet<WalletTransaction> WalletTransactions { get; }
    DbSet<LinkedBankAccount> LinkedBankAccounts { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<NotificationMessage> NotificationMessages { get; }
    DbSet<LoginAttempt> LoginAttempts { get; }
    DbSet<Referral> Referrals { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
