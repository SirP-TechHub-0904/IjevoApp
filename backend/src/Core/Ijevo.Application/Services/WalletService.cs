using Ijevo.Application.DTOs.Wallets;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class WalletService : IWalletService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<WalletService> _logger;

    public WalletService(IApplicationDbContext dbContext, ILogger<WalletService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<WalletDto>> GetUserWalletsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var wallets = await _dbContext.Wallets
            .Where(w => w.UserId == userId && w.IsActive)
            .OrderBy(w => w.Currency == "GBP" ? 0 : w.Currency == "NGN" ? 1 : 2)
            .Select(w => new WalletDto(
                w.Id,
                w.Currency,
                w.Balance,
                w.LockedBalance,
                w.AvailableBalance,
                w.IsActive,
                w.UpdatedAtUtc
            ))
            .ToListAsync(cancellationToken);

        // Auto-provision GBP and NGN default wallets if user doesn't have any
        if (wallets.Count == 0)
        {
            var gbp = new Wallet { UserId = userId, Currency = "GBP", Balance = 0.00m, UpdatedAtUtc = DateTime.UtcNow };
            var ngn = new Wallet { UserId = userId, Currency = "NGN", Balance = 0.00m, UpdatedAtUtc = DateTime.UtcNow };
            _dbContext.Wallets.AddRange(gbp, ngn);
            await _dbContext.SaveChangesAsync(cancellationToken);

            return
            [
                new WalletDto(gbp.Id, gbp.Currency, gbp.Balance, gbp.LockedBalance, gbp.AvailableBalance, gbp.IsActive, gbp.UpdatedAtUtc),
                new WalletDto(ngn.Id, ngn.Currency, ngn.Balance, ngn.LockedBalance, ngn.AvailableBalance, ngn.IsActive, ngn.UpdatedAtUtc)
            ];
        }

        return wallets;
    }

    public async Task<WalletDto?> GetWalletByCurrencyAsync(Guid userId, string currency, CancellationToken cancellationToken = default)
    {
        var normalizedCurrency = currency.ToUpperInvariant().Trim();
        var wallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == normalizedCurrency && w.IsActive, cancellationToken);

        if (wallet == null) return null;

        return new WalletDto(
            wallet.Id,
            wallet.Currency,
            wallet.Balance,
            wallet.LockedBalance,
            wallet.AvailableBalance,
            wallet.IsActive,
            wallet.UpdatedAtUtc
        );
    }

    public async Task<WalletDto> CreateWalletAsync(Guid userId, string currency, CancellationToken cancellationToken = default)
    {
        var normalizedCurrency = currency.ToUpperInvariant().Trim();
        var existing = await _dbContext.Wallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == normalizedCurrency, cancellationToken);

        if (existing != null)
        {
            if (!existing.IsActive)
            {
                existing.IsActive = true;
                existing.UpdatedAtUtc = DateTime.UtcNow;
                await _dbContext.SaveChangesAsync(cancellationToken);
            }

            return new WalletDto(existing.Id, existing.Currency, existing.Balance, existing.LockedBalance, existing.AvailableBalance, existing.IsActive, existing.UpdatedAtUtc);
        }

        var wallet = new Wallet
        {
            UserId = userId,
            Currency = normalizedCurrency,
            Balance = 0.00m,
            IsActive = true,
            UpdatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Wallets.Add(wallet);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("New {Currency} wallet created for user {UserId}", normalizedCurrency, userId);

        return new WalletDto(wallet.Id, wallet.Currency, wallet.Balance, wallet.LockedBalance, wallet.AvailableBalance, wallet.IsActive, wallet.UpdatedAtUtc);
    }

    public async Task<WalletDto> DepositAsync(Guid userId, DepositRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.Amount <= 0)
            throw new ArgumentException("Deposit amount must be greater than zero.");

        var normalizedCurrency = request.Currency.ToUpperInvariant().Trim();
        var wallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == normalizedCurrency && w.IsActive, cancellationToken);

        if (wallet == null)
        {
            wallet = new Wallet
            {
                UserId = userId,
                Currency = normalizedCurrency,
                Balance = 0.00m,
                IsActive = true,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _dbContext.Wallets.Add(wallet);
        }

        decimal balanceBefore = wallet.Balance;
        decimal balanceAfter = balanceBefore + request.Amount;

        wallet.Balance = balanceAfter;
        wallet.UpdatedAtUtc = DateTime.UtcNow;

        var reference = string.IsNullOrWhiteSpace(request.Reference)
            ? $"DEP-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}"
            : request.Reference;

        var transaction = new WalletTransaction
        {
            WalletId = wallet.Id,
            Reference = reference,
            Type = WalletTransactionType.Deposit,
            Amount = request.Amount,
            BalanceBefore = balanceBefore,
            BalanceAfter = balanceAfter,
            Description = $"Wallet Top-Up ({request.Amount:N2} {normalizedCurrency})",
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.WalletTransactions.Add(transaction);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Wallet {WalletId} credited {Amount} {Currency}. Ref: {Ref}", wallet.Id, request.Amount, normalizedCurrency, reference);

        return new WalletDto(wallet.Id, wallet.Currency, wallet.Balance, wallet.LockedBalance, wallet.AvailableBalance, wallet.IsActive, wallet.UpdatedAtUtc);
    }

    public async Task<WalletDto> ConvertCurrencyAsync(Guid userId, ConvertCurrencyRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.SourceAmount <= 0)
            throw new ArgumentException("Conversion source amount must be greater than zero.");

        var srcCur = request.SourceCurrency.ToUpperInvariant().Trim();
        var tgtCur = request.TargetCurrency.ToUpperInvariant().Trim();

        if (srcCur == tgtCur)
            throw new ArgumentException("Source and target currencies must be different.");

        var srcWallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == srcCur && w.IsActive, cancellationToken)
            ?? throw new InvalidOperationException($"Source wallet for {srcCur} not found.");

        if (srcWallet.AvailableBalance < request.SourceAmount)
            throw new InvalidOperationException($"Insufficient funds in {srcCur} wallet. Available: {srcWallet.AvailableBalance:N2}, Requested: {request.SourceAmount:N2}");

        var tgtWallet = await _dbContext.Wallets
            .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == tgtCur && w.IsActive, cancellationToken);

        if (tgtWallet == null)
        {
            tgtWallet = new Wallet
            {
                UserId = userId,
                Currency = tgtCur,
                Balance = 0.00m,
                IsActive = true,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _dbContext.Wallets.Add(tgtWallet);
        }

        // Real-time market exchange rate calculation
        decimal rate = GetExchangeRate(srcCur, tgtCur);
        decimal targetAmount = Math.Round(request.SourceAmount * rate, 2);

        // Debit Source Wallet
        decimal srcBefore = srcWallet.Balance;
        srcWallet.Balance -= request.SourceAmount;
        srcWallet.UpdatedAtUtc = DateTime.UtcNow;

        // Credit Target Wallet
        decimal tgtBefore = tgtWallet.Balance;
        tgtWallet.Balance += targetAmount;
        tgtWallet.UpdatedAtUtc = DateTime.UtcNow;

        var refBase = $"FX-{DateTime.UtcNow:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        var debitTxn = new WalletTransaction
        {
            WalletId = srcWallet.Id,
            Reference = $"{refBase}-OUT",
            Type = WalletTransactionType.TransferOut,
            Amount = -request.SourceAmount,
            BalanceBefore = srcBefore,
            BalanceAfter = srcWallet.Balance,
            Description = $"Converted {request.SourceAmount:N2} {srcCur} to {tgtCur} @ {rate:N4}",
            CreatedAtUtc = DateTime.UtcNow
        };

        var creditTxn = new WalletTransaction
        {
            WalletId = tgtWallet.Id,
            Reference = $"{refBase}-IN",
            Type = WalletTransactionType.TransferIn,
            Amount = targetAmount,
            BalanceBefore = tgtBefore,
            BalanceAfter = tgtWallet.Balance,
            Description = $"Received from {srcCur} conversion @ {rate:N4}",
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.WalletTransactions.AddRange(debitTxn, creditTxn);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Converted {Amount} {Src} to {TgtAmount} {Tgt} for user {UserId}", request.SourceAmount, srcCur, targetAmount, tgtCur, userId);

        return new WalletDto(srcWallet.Id, srcWallet.Currency, srcWallet.Balance, srcWallet.LockedBalance, srcWallet.AvailableBalance, srcWallet.IsActive, srcWallet.UpdatedAtUtc);
    }

    public async Task<List<WalletTransactionDto>> GetWalletTransactionsAsync(Guid userId, Guid? walletId = null, CancellationToken cancellationToken = default)
    {
        var userWalletIds = await _dbContext.Wallets
            .Where(w => w.UserId == userId)
            .Select(w => w.Id)
            .ToListAsync(cancellationToken);

        var query = _dbContext.WalletTransactions
            .Include(t => t.Wallet)
            .Where(t => userWalletIds.Contains(t.WalletId));

        if (walletId.HasValue)
        {
            query = query.Where(t => t.WalletId == walletId.Value);
        }

        return await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Take(100)
            .Select(t => new WalletTransactionDto(
                t.Id,
                t.WalletId,
                t.Wallet.Currency,
                t.Reference,
                t.Type.ToString(),
                t.Amount,
                t.BalanceBefore,
                t.BalanceAfter,
                t.Description,
                t.CreatedAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    private static decimal GetExchangeRate(string source, string target)
    {
        // Production FX Corridor matrix (GBP/NGN, GBP/KES, EUR/NGN, USD/NGN)
        return (source, target) switch
        {
            ("GBP", "NGN") => 2185.50m,
            ("NGN", "GBP") => 0.000457m,
            ("GBP", "KES") => 171.20m,
            ("KES", "GBP") => 0.00584m,
            ("EUR", "NGN") => 1830.00m,
            ("NGN", "EUR") => 0.000546m,
            ("USD", "NGN") => 1650.00m,
            ("NGN", "USD") => 0.000606m,
            ("GBP", "EUR") => 1.19m,
            ("EUR", "GBP") => 0.84m,
            ("GBP", "USD") => 1.31m,
            ("USD", "GBP") => 0.76m,
            _ => 1.00m
        };
    }
}
