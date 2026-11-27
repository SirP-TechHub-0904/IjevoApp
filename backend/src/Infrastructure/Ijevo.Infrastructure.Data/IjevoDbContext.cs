using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ijevo.Infrastructure.Data;

public class IjevoDbContext : DbContext, IApplicationDbContext
{
    private readonly IAesEncryptionService? _encryptionService;

    public IjevoDbContext(DbContextOptions<IjevoDbContext> options, IAesEncryptionService? encryptionService = null)
        : base(options)
    {
        _encryptionService = encryptionService;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<OtpCode> OtpCodes => Set<OtpCode>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Recipient> Recipients => Set<Recipient>();
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<Transfer> Transfers => Set<Transfer>();
    public DbSet<Wallet> Wallets => Set<Wallet>();
    public DbSet<WalletTransaction> WalletTransactions => Set<WalletTransaction>();
    public DbSet<LinkedBankAccount> LinkedBankAccounts => Set<LinkedBankAccount>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<NotificationMessage> NotificationMessages => Set<NotificationMessage>();
    public DbSet<LoginAttempt> LoginAttempts => Set<LoginAttempt>();
    public DbSet<Referral> Referrals => Set<Referral>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // If encryption service is available, apply encryption converter to PII columns
        if (_encryptionService != null)
        {
            var encryptConverter = new ValueConverter<string, string>(
                v => _encryptionService.Encrypt(v),
                v => _encryptionService.Decrypt(v)
            );

            var encryptNullableConverter = new ValueConverter<string?, string?>(
                v => v == null ? null : _encryptionService.Encrypt(v),
                v => v == null ? null : _encryptionService.Decrypt(v)
            );

            // Encrypt user sensitive info
            modelBuilder.Entity<User>(builder =>
            {
                builder.Property(u => u.PhoneNumber).HasConversion(encryptConverter);
                builder.Property(u => u.IdentificationNumber).HasConversion(encryptNullableConverter);
            });

            // Encrypt recipient sensitive bank info
            modelBuilder.Entity<Recipient>(builder =>
            {
                builder.Property(r => r.AccountNumber).HasConversion(encryptNullableConverter);
                builder.Property(r => r.MobileNumber).HasConversion(encryptNullableConverter);
            });

            // Encrypt Plaid access token
            modelBuilder.Entity<LinkedBankAccount>(builder =>
            {
                builder.Property(b => b.PlaidAccessToken).HasConversion(encryptConverter);
            });
        }

        // User Configuration
        modelBuilder.Entity<User>(builder =>
        {
            builder.HasKey(u => u.Id);
            builder.HasIndex(u => u.Email).IsUnique();
            builder.HasIndex(u => u.ReferralCode).IsUnique();
            builder.Property(u => u.Email).HasMaxLength(256).IsRequired();
            builder.Property(u => u.ReferralCode).HasMaxLength(20).IsRequired();
            builder.Property(u => u.PasswordHash).IsRequired();
            builder.Property(u => u.SecurityStamp).HasMaxLength(100).IsRequired();
            builder.Property(u => u.FirstName).HasMaxLength(100);
            builder.Property(u => u.LastName).HasMaxLength(100);
            builder.Property(u => u.CountryOfResidence).HasMaxLength(3);
            builder.Property(u => u.DeletionReason).HasMaxLength(500);
            builder.Property(u => u.ReferralEarningsGbp).HasPrecision(18, 2);
            builder.Property(u => u.TransactionPinHash).HasMaxLength(256);
            builder.HasQueryFilter(u => !u.IsDeleted);

            builder.HasOne(u => u.ReferredByUser)
                   .WithMany()
                   .HasForeignKey(u => u.ReferredByUserId)
                   .OnDelete(DeleteBehavior.Restrict);
        });

        // OtpCode Configuration
        modelBuilder.Entity<OtpCode>(builder =>
        {
            builder.HasKey(o => o.Id);
            builder.HasIndex(o => new { o.UserId, o.Purpose, o.IsUsed });
            builder.Property(o => o.CodeHash).HasMaxLength(128).IsRequired();
            builder.Property(o => o.Target).HasMaxLength(256).IsRequired();
            builder.HasQueryFilter(o => !o.User.IsDeleted);

            builder.HasOne(o => o.User)
                   .WithMany(u => u.OtpCodes)
                   .HasForeignKey(o => o.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // RefreshToken Configuration
        modelBuilder.Entity<RefreshToken>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.HasIndex(r => r.Token).IsUnique();
            builder.Property(r => r.Token).HasMaxLength(256).IsRequired();
            builder.Property(r => r.ReplacedByToken).HasMaxLength(256);
            builder.Property(r => r.CreatedByIp).HasMaxLength(50);
            builder.HasQueryFilter(r => !r.User.IsDeleted);

            builder.HasOne(r => r.User)
                   .WithMany(u => u.RefreshTokens)
                   .HasForeignKey(r => r.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // Recipient Configuration
        modelBuilder.Entity<Recipient>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.Property(r => r.FullName).HasMaxLength(200).IsRequired();
            builder.Property(r => r.DestinationCountryCode).HasMaxLength(3).IsRequired();
            builder.Property(r => r.DestinationCurrency).HasMaxLength(3).IsRequired();
            builder.HasQueryFilter(r => !r.User.IsDeleted);

            builder.HasOne(r => r.User)
                   .WithMany(u => u.Recipients)
                   .HasForeignKey(r => r.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // Transfer Configuration
        modelBuilder.Entity<Transfer>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.HasIndex(t => t.ReferenceNumber).IsUnique();
            builder.Property(t => t.ReferenceNumber).HasMaxLength(50).IsRequired();
            builder.Property(t => t.SendAmount).HasPrecision(18, 4);
            builder.Property(t => t.PayoutAmount).HasPrecision(18, 4);
            builder.Property(t => t.GrossProfitGbp).HasPrecision(18, 4);
            builder.Property(t => t.SendCurrency).HasMaxLength(3).IsRequired();
            builder.Property(t => t.PayoutCurrency).HasMaxLength(3).IsRequired();
            builder.HasQueryFilter(t => !t.User.IsDeleted);

            builder.HasOne(t => t.User)
                   .WithMany(u => u.Transfers)
                   .HasForeignKey(t => t.UserId)
                   .OnDelete(DeleteBehavior.Restrict);
        });

        // Quote Configuration
        modelBuilder.Entity<Quote>(builder =>
        {
            builder.HasKey(q => q.Id);
            builder.Property(q => q.SourceAmount).HasPrecision(18, 4);
            builder.Property(q => q.DestinationAmount).HasPrecision(18, 4);
            builder.Property(q => q.MarketExchangeRate).HasPrecision(18, 6);
            builder.Property(q => q.AppliedExchangeRate).HasPrecision(18, 6);
            builder.Property(q => q.SpreadPercentage).HasPrecision(5, 2);
            builder.Property(q => q.TransferFee).HasPrecision(18, 4);
        });

        // Wallet Configuration
        modelBuilder.Entity<Wallet>(builder =>
        {
            builder.HasKey(w => w.Id);
            builder.HasIndex(w => new { w.UserId, w.Currency }).IsUnique();
            builder.Property(w => w.Currency).HasMaxLength(3).IsRequired();
            builder.Property(w => w.Balance).HasPrecision(18, 4);
            builder.Property(w => w.LockedBalance).HasPrecision(18, 4);
            builder.Property(w => w.RowVersion).IsRowVersion();
            builder.Ignore(w => w.AvailableBalance);
            builder.HasQueryFilter(w => !w.User.IsDeleted);

            builder.HasOne(w => w.User)
                   .WithMany(u => u.Wallets)
                   .HasForeignKey(w => w.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // WalletTransaction (Immutable Ledger) Configuration
        modelBuilder.Entity<WalletTransaction>(builder =>
        {
            builder.HasKey(t => t.Id);
            builder.HasIndex(t => t.WalletId);
            builder.HasIndex(t => t.Reference).IsUnique();
            builder.Property(t => t.Reference).HasMaxLength(60).IsRequired();
            builder.Property(t => t.Amount).HasPrecision(18, 4);
            builder.Property(t => t.BalanceBefore).HasPrecision(18, 4);
            builder.Property(t => t.BalanceAfter).HasPrecision(18, 4);
            builder.Property(t => t.Description).HasMaxLength(255);
            builder.HasQueryFilter(t => !t.Wallet.User.IsDeleted);

            builder.HasOne(t => t.Wallet)
                   .WithMany(w => w.Transactions)
                   .HasForeignKey(t => t.WalletId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(t => t.Transfer)
                   .WithMany()
                   .HasForeignKey(t => t.TransferId)
                   .OnDelete(DeleteBehavior.SetNull);
        });

        // LinkedBankAccount Configuration
        modelBuilder.Entity<LinkedBankAccount>(builder =>
        {
            builder.HasKey(b => b.Id);
            builder.HasIndex(b => new { b.UserId, b.PlaidAccountId }).IsUnique();
            builder.Property(b => b.PlaidItemId).HasMaxLength(100).IsRequired();
            builder.Property(b => b.PlaidAccountId).HasMaxLength(100).IsRequired();
            builder.Property(b => b.InstitutionName).HasMaxLength(150);
            builder.Property(b => b.AccountName).HasMaxLength(150);
            builder.Property(b => b.AccountMask).HasMaxLength(10);
            builder.Property(b => b.Currency).HasMaxLength(3);
            builder.HasQueryFilter(b => !b.User.IsDeleted);

            builder.HasOne(b => b.User)
                   .WithMany(u => u.LinkedBankAccounts)
                   .HasForeignKey(b => b.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // AuditLog Configuration
        modelBuilder.Entity<AuditLog>(builder =>
        {
            builder.HasKey(a => a.Id);
            builder.HasIndex(a => a.EntityName);
            builder.HasIndex(a => a.EntityId);
            builder.HasIndex(a => a.TimestampUtc);
            builder.Property(a => a.EntityName).HasMaxLength(100).IsRequired();
            builder.Property(a => a.EntityId).HasMaxLength(100).IsRequired();
            builder.Property(a => a.Action).HasMaxLength(20).IsRequired();
            builder.Property(a => a.UserEmail).HasMaxLength(256);
            builder.Property(a => a.IpAddress).HasMaxLength(50);
        });

        // NotificationMessage Configuration
        modelBuilder.Entity<NotificationMessage>(builder =>
        {
            builder.HasKey(n => n.Id);
            builder.HasIndex(n => new { n.Status, n.Channel });
            builder.HasIndex(n => new { n.UserId, n.IsRead });
            builder.Property(n => n.Target).HasMaxLength(256).IsRequired();
            builder.Property(n => n.Title).HasMaxLength(200).IsRequired();
            builder.Property(n => n.LastError).HasMaxLength(500);

            builder.HasOne(n => n.User)
                   .WithMany()
                   .HasForeignKey(n => n.UserId)
                   .OnDelete(DeleteBehavior.Cascade);
        });

        // LoginAttempt Configuration (Security / Brute-Force Audit)
        modelBuilder.Entity<LoginAttempt>(builder =>
        {
            builder.HasKey(l => l.Id);
            builder.HasIndex(l => new { l.AttemptedEmail, l.TimestampUtc });
            builder.HasIndex(l => new { l.IpAddress, l.TimestampUtc });
            builder.HasIndex(l => new { l.UserId, l.TimestampUtc });
            builder.Property(l => l.AttemptedEmail).HasMaxLength(256).IsRequired();
            builder.Property(l => l.FailureReason).HasMaxLength(150);
            builder.Property(l => l.IpAddress).HasMaxLength(50);
            builder.Property(l => l.UserAgent).HasMaxLength(300);
        });

        // Referral Configuration
        modelBuilder.Entity<Referral>(builder =>
        {
            builder.HasKey(r => r.Id);
            builder.HasIndex(r => r.ReferrerId);
            builder.HasIndex(r => r.ReferredUserId).IsUnique();
            builder.Property(r => r.RewardAmountGbp).HasPrecision(18, 2);
            builder.Property(r => r.FriendDiscountGbp).HasPrecision(18, 2);
            builder.HasQueryFilter(r => !r.Referrer.IsDeleted && !r.ReferredUser.IsDeleted);

            builder.HasOne(r => r.Referrer)
                   .WithMany(u => u.ReferralsGiven)
                   .HasForeignKey(r => r.ReferrerId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(r => r.ReferredUser)
                   .WithOne(u => u.ReferralReceived)
                   .HasForeignKey<Referral>(r => r.ReferredUserId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasOne(r => r.QualifiedTransfer)
                   .WithMany()
                   .HasForeignKey(r => r.QualifiedTransferId)
                   .OnDelete(DeleteBehavior.SetNull);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        OnBeforeSaveChanges();
        return await base.SaveChangesAsync(cancellationToken);
    }

    private void OnBeforeSaveChanges()
    {
        ChangeTracker.DetectChanges();
        var auditEntries = new List<AuditLog>();

        // High-security exclusions (never log secrets or noisy binary tokens)
        var excludedProperties = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "PasswordHash",
            "SecurityStamp",
            "RowVersion"
        };

        // Entities subject to compliance change auditing
        var auditedEntityNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            nameof(User),
            nameof(Wallet),
            nameof(Transfer),
            nameof(Recipient),
            nameof(LinkedBankAccount)
        };

        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.Entity is NotificationMessage || entry.Entity is OtpCode || entry.Entity is RefreshToken)
                continue;

            var entityName = entry.Entity.GetType().Name;
            if (!auditedEntityNames.Contains(entityName))
                continue;

            if (entry.State == EntityState.Detached || entry.State == EntityState.Unchanged)
                continue;

            var primaryKey = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString() ?? string.Empty;

            var audit = new AuditLog
            {
                EntityName = entityName,
                EntityId = primaryKey,
                TimestampUtc = DateTime.UtcNow
            };

            switch (entry.State)
            {
                case EntityState.Added:
                    audit.Action = "Insert";
                    var newValues = new Dictionary<string, object?>();
                    foreach (var prop in entry.Properties)
                    {
                        if (excludedProperties.Contains(prop.Metadata.Name)) continue;
                        newValues[prop.Metadata.Name] = prop.CurrentValue;
                    }
                    audit.ChangesJson = System.Text.Json.JsonSerializer.Serialize(newValues);
                    auditEntries.Add(audit);
                    break;

                case EntityState.Deleted:
                    audit.Action = "Delete";
                    auditEntries.Add(audit);
                    break;

                case EntityState.Modified:
                    audit.Action = "Update";
                    var diffs = new Dictionary<string, object>();
                    foreach (var prop in entry.Properties)
                    {
                        if (excludedProperties.Contains(prop.Metadata.Name)) continue;
                        if (prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue))
                        {
                            diffs[prop.Metadata.Name] = new
                            {
                                Old = prop.OriginalValue,
                                New = prop.CurrentValue
                            };
                        }
                    }

                    // Only log if business properties actually changed
                    if (diffs.Count > 0)
                    {
                        audit.ChangesJson = System.Text.Json.JsonSerializer.Serialize(diffs);
                        auditEntries.Add(audit);
                    }
                    break;
            }
        }

        if (auditEntries.Count > 0)
        {
            AuditLogs.AddRange(auditEntries);
        }
    }
}

public class IjevoDbContextFactory : IDesignTimeDbContextFactory<IjevoDbContext>
{
    public IjevoDbContext CreateDbContext(string[] args)
    {
        // 1. Check direct environment variables
        string? connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
                                ?? Environment.GetEnvironmentVariable("SQL_CONNECTION_STRING");

        string? aesKey = Environment.GetEnvironmentVariable("Security__AesKey")
                      ?? Environment.GetEnvironmentVariable("AES_KEY");

        // 2. Search upwards for .env file (supports running from Solution root, Ijevo.Api, or Package Manager Console)
        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrWhiteSpace(aesKey))
        {
            var dir = Directory.GetCurrentDirectory();
            while (!string.IsNullOrEmpty(dir))
            {
                var candidatePaths = new[]
                {
                    Path.Combine(dir, ".env"),
                    Path.Combine(dir, "src", "Presentation", "Ijevo.Api", ".env"),
                    Path.Combine(dir, "Presentation", "Ijevo.Api", ".env"),
                    Path.Combine(dir, "backend", "src", "Presentation", "Ijevo.Api", ".env")
                };

                string? foundFile = null;
                foreach (var candidate in candidatePaths)
                {
                    if (File.Exists(candidate))
                    {
                        foundFile = candidate;
                        break;
                    }
                }

                if (foundFile != null)
                {
                    foreach (var line in File.ReadAllLines(foundFile))
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("#") || !trimmed.Contains('=')) continue;
                        var parts = trimmed.Split('=', 2);
                        var key = parts[0].Trim();
                        var val = parts[1].Trim().Trim('"').Trim('\'');

                        if ((key == "ConnectionStrings__DefaultConnection" || key == "SQL_CONNECTION_STRING") && string.IsNullOrWhiteSpace(connectionString))
                            connectionString = val;
                        if ((key == "Security__AesKey" || key == "AES_KEY") && string.IsNullOrWhiteSpace(aesKey))
                            aesKey = val;
                    }
                    break;
                }

                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
        }

        connectionString ??= "Server=(localdb)\\mssqllocaldb;Database=IjevoDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True";
        aesKey = string.IsNullOrWhiteSpace(aesKey) ? Convert.ToBase64String(new byte[32]) : aesKey;

        var optionsBuilder = new DbContextOptionsBuilder<IjevoDbContext>();
        optionsBuilder.UseSqlServer(connectionString);

        return new IjevoDbContext(optionsBuilder.Options, new AesEncryptionService(aesKey));
    }
}
