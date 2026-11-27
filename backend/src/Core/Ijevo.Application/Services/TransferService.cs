using Ijevo.Application.DTOs.Transfers;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class TransferService : ITransferService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly IReferralService _referralService;
    private readonly IPinService _pinService;
    private readonly ILogger<TransferService> _logger;

    public TransferService(
        IApplicationDbContext dbContext,
        IReferralService referralService,
        IPinService pinService,
        ILogger<TransferService> logger)
    {
        _dbContext = dbContext;
        _referralService = referralService;
        _pinService = pinService;
        _logger = logger;
    }

    public async Task<QuoteResponseDto> CreateQuoteAsync(QuoteRequestDto request, CancellationToken cancellationToken = default)
    {
        if (request.SourceAmount <= 0)
            throw new ArgumentException("Source amount must be greater than zero.");

        var src = request.SourceCurrency.ToUpperInvariant().Trim();
        var dst = request.DestinationCurrency.ToUpperInvariant().Trim();

        decimal marketRate = GetMarketRate(src, dst);
        decimal spreadPct = 0.005m; // 0.5% FX spread
        decimal appliedRate = Math.Round(marketRate * (1 - spreadPct), 4);
        decimal destinationAmount = Math.Round(request.SourceAmount * appliedRate, 2);
        decimal transferFee = 0.00m; // Zero fee promotional pricing

        var quote = new Quote
        {
            SourceCurrency = src,
            DestinationCurrency = dst,
            SourceAmount = request.SourceAmount,
            DestinationAmount = destinationAmount,
            MarketExchangeRate = marketRate,
            AppliedExchangeRate = appliedRate,
            SpreadPercentage = spreadPct,
            TransferFee = transferFee,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            IsUsed = false,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Quotes.Add(quote);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Generated FX Quote {QuoteId}: {Amount} {Src} -> {DstAmount} {Dst} @ {Rate}",
            quote.Id, request.SourceAmount, src, destinationAmount, dst, appliedRate);

        return new QuoteResponseDto(
            quote.Id,
            quote.SourceCurrency,
            quote.DestinationCurrency,
            quote.SourceAmount,
            quote.DestinationAmount,
            quote.MarketExchangeRate,
            quote.AppliedExchangeRate,
            quote.TransferFee,
            quote.ExpiresAtUtc
        );
    }

    public async Task<QuoteResponseDto?> GetQuoteByIdAsync(Guid quoteId, CancellationToken cancellationToken = default)
    {
        var q = await _dbContext.Quotes.FirstOrDefaultAsync(x => x.Id == quoteId, cancellationToken);
        if (q == null) return null;

        return new QuoteResponseDto(
            q.Id,
            q.SourceCurrency,
            q.DestinationCurrency,
            q.SourceAmount,
            q.DestinationAmount,
            q.MarketExchangeRate,
            q.AppliedExchangeRate,
            q.TransferFee,
            q.ExpiresAtUtc
        );
    }

    public async Task<TransferDto> CreateTransferAsync(Guid userId, CreateTransferRequestDto request, CancellationToken cancellationToken = default)
    {
        var quote = await _dbContext.Quotes
            .FirstOrDefaultAsync(q => q.Id == request.QuoteId, cancellationToken)
            ?? throw new InvalidOperationException("Quote not found.");

        if (quote.IsUsed)
            throw new InvalidOperationException("This FX quote has already been utilized.");

        if (DateTime.UtcNow > quote.ExpiresAtUtc)
            throw new InvalidOperationException("This FX quote has expired. Please calculate a fresh exchange rate.");

        var recipient = await _dbContext.Recipients
            .FirstOrDefaultAsync(r => r.Id == request.RecipientId && r.UserId == userId, cancellationToken)
            ?? throw new InvalidOperationException("Recipient not found or does not belong to your account.");

        quote.IsUsed = true;

        var referenceNumber = $"IJV-{DateTime.UtcNow:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";

        var transfer = new Transfer
        {
            ReferenceNumber = referenceNumber,
            UserId = userId,
            RecipientId = recipient.Id,
            QuoteId = quote.Id,
            SendAmount = quote.SourceAmount,
            SendCurrency = quote.SourceCurrency,
            PayoutAmount = quote.DestinationAmount,
            PayoutCurrency = quote.DestinationCurrency,
            GrossProfitGbp = Math.Round(quote.SourceAmount * quote.SpreadPercentage, 2),
            Status = TransferStatus.PaymentReceived,
            PaymentMethod = request.PaymentMethod,
            PaymentReference = request.PaymentReference ?? referenceNumber,
            CreatedAtUtc = DateTime.UtcNow,
            PaidAtUtc = DateTime.UtcNow
        };

        // If paying via InAppWallet, enforce Transaction PIN authorization and deduct from user's wallet
        if (request.PaymentMethod == PaymentMethodType.InAppWallet)
        {
            if (string.IsNullOrWhiteSpace(request.TransactionPin))
            {
                throw new InvalidOperationException("Transaction PIN is required to authorize transfer from in-app wallet.");
            }

            var pinVerification = await _pinService.VerifyPinAsync(userId, request.TransactionPin, cancellationToken);
            if (!pinVerification.Success)
            {
                throw new InvalidOperationException(pinVerification.Message);
            }

            var wallet = await _dbContext.Wallets
                .FirstOrDefaultAsync(w => w.UserId == userId && w.Currency == quote.SourceCurrency && w.IsActive, cancellationToken)
                ?? throw new InvalidOperationException($"No active {quote.SourceCurrency} wallet found to fund transfer.");

            if (wallet.AvailableBalance < quote.SourceAmount)
                throw new InvalidOperationException($"Insufficient wallet balance. Available: {wallet.AvailableBalance:N2}, Required: {quote.SourceAmount:N2}");

            decimal before = wallet.Balance;
            wallet.Balance -= quote.SourceAmount;
            wallet.UpdatedAtUtc = DateTime.UtcNow;

            var txn = new WalletTransaction
            {
                WalletId = wallet.Id,
                Reference = referenceNumber,
                Type = WalletTransactionType.TransferOut,
                Amount = -quote.SourceAmount,
                BalanceBefore = before,
                BalanceAfter = wallet.Balance,
                Description = $"Ijevo Send transfer to {recipient.FullName} ({quote.DestinationAmount:N2} {quote.DestinationCurrency})",
                CreatedAtUtc = DateTime.UtcNow
            };

            _dbContext.WalletTransactions.Add(txn);
        }

        _dbContext.Transfers.Add(transfer);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Transfer {TransferId} ({Ref}) successfully created for user {UserId}", transfer.Id, transfer.ReferenceNumber, userId);

        // Check and evaluate referral reward trigger if transfer meets criteria (>= £50, first transfer)
        try
        {
            await _referralService.ProcessReferralRewardForTransferAsync(transfer.Id, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to evaluate referral reward for transfer {TransferId}", transfer.Id);
        }

        return new TransferDto(
            transfer.Id,
            transfer.ReferenceNumber,
            recipient.FullName,
            recipient.DestinationCountryCode,
            transfer.SendAmount,
            transfer.SendCurrency,
            transfer.PayoutAmount,
            transfer.PayoutCurrency,
            quote.AppliedExchangeRate,
            quote.TransferFee,
            transfer.Status.ToString(),
            transfer.PaymentMethod.ToString(),
            recipient.BankName,
            recipient.AccountNumber,
            transfer.CreatedAtUtc,
            transfer.PaidAtUtc,
            transfer.DisbursedAtUtc
        );
    }

    public async Task<List<TransferDto>> GetUserTransfersAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Transfers
            .Include(t => t.Recipient)
            .Include(t => t.Quote)
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => new TransferDto(
                t.Id,
                t.ReferenceNumber,
                t.Recipient.FullName,
                t.Recipient.DestinationCountryCode,
                t.SendAmount,
                t.SendCurrency,
                t.PayoutAmount,
                t.PayoutCurrency,
                t.Quote.AppliedExchangeRate,
                t.Quote.TransferFee,
                t.Status.ToString(),
                t.PaymentMethod.ToString(),
                t.Recipient.BankName,
                t.Recipient.AccountNumber,
                t.CreatedAtUtc,
                t.PaidAtUtc,
                t.DisbursedAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<TransferDto?> GetTransferByIdAsync(Guid userId, Guid transferId, CancellationToken cancellationToken = default)
    {
        var t = await _dbContext.Transfers
            .Include(x => x.Recipient)
            .Include(x => x.Quote)
            .FirstOrDefaultAsync(x => x.Id == transferId && x.UserId == userId, cancellationToken);

        if (t == null) return null;

        return new TransferDto(
            t.Id,
            t.ReferenceNumber,
            t.Recipient.FullName,
            t.Recipient.DestinationCountryCode,
            t.SendAmount,
            t.SendCurrency,
            t.PayoutAmount,
            t.PayoutCurrency,
            t.Quote.AppliedExchangeRate,
            t.Quote.TransferFee,
            t.Status.ToString(),
            t.PaymentMethod.ToString(),
            t.Recipient.BankName,
            t.Recipient.AccountNumber,
            t.CreatedAtUtc,
            t.PaidAtUtc,
            t.DisbursedAtUtc
        );
    }

    private static decimal GetMarketRate(string source, string destination)
    {
        return (source, destination) switch
        {
            ("GBP", "NGN") => 2185.50m,
            ("EUR", "NGN") => 1830.00m,
            ("USD", "NGN") => 1650.00m,
            ("CAD", "NGN") => 1205.00m,
            ("GBP", "KES") => 171.20m,
            ("EUR", "KES") => 143.50m,
            ("USD", "KES") => 129.80m,
            ("GBP", "GHS") => 20.40m,
            _ => 1.00m
        };
    }
}
