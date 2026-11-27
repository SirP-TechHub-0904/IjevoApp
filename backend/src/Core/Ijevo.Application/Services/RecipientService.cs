using Ijevo.Application.DTOs.Recipients;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class RecipientService : IRecipientService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<RecipientService> _logger;

    public RecipientService(IApplicationDbContext dbContext, ILogger<RecipientService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<List<RecipientDto>> GetUserRecipientsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.Recipients
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAtUtc)
            .Select(r => new RecipientDto(
                r.Id,
                r.FullName,
                r.DestinationCountryCode,
                r.DestinationCurrency,
                r.PayoutMethod.ToString(),
                r.BankCode,
                r.BankName,
                r.AccountNumber,
                r.MobileMoneyOperator,
                r.MobileNumber,
                r.CreatedAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<RecipientDto?> GetRecipientByIdAsync(Guid userId, Guid recipientId, CancellationToken cancellationToken = default)
    {
        var r = await _dbContext.Recipients
            .FirstOrDefaultAsync(x => x.Id == recipientId && x.UserId == userId, cancellationToken);

        if (r == null) return null;

        return new RecipientDto(
            r.Id,
            r.FullName,
            r.DestinationCountryCode,
            r.DestinationCurrency,
            r.PayoutMethod.ToString(),
            r.BankCode,
            r.BankName,
            r.AccountNumber,
            r.MobileMoneyOperator,
            r.MobileNumber,
            r.CreatedAtUtc
        );
    }

    public async Task<RecipientDto> CreateRecipientAsync(Guid userId, CreateRecipientRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
            throw new ArgumentException("Recipient full name is required.");

        var recipient = new Recipient
        {
            UserId = userId,
            FullName = request.FullName.Trim(),
            DestinationCountryCode = request.DestinationCountryCode.ToUpperInvariant().Trim(),
            DestinationCurrency = request.DestinationCurrency.ToUpperInvariant().Trim(),
            PayoutMethod = request.PayoutMethod,
            BankCode = request.BankCode?.Trim(),
            BankName = request.BankName?.Trim(),
            AccountNumber = request.AccountNumber?.Trim(),
            MobileMoneyOperator = request.MobileMoneyOperator?.Trim(),
            MobileNumber = request.MobileNumber?.Trim(),
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.Recipients.Add(recipient);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("New recipient {RecipientId} ({Name}) added for user {UserId}", recipient.Id, recipient.FullName, userId);

        return new RecipientDto(
            recipient.Id,
            recipient.FullName,
            recipient.DestinationCountryCode,
            recipient.DestinationCurrency,
            recipient.PayoutMethod.ToString(),
            recipient.BankCode,
            recipient.BankName,
            recipient.AccountNumber,
            recipient.MobileMoneyOperator,
            recipient.MobileNumber,
            recipient.CreatedAtUtc
        );
    }

    public async Task<bool> DeleteRecipientAsync(Guid userId, Guid recipientId, CancellationToken cancellationToken = default)
    {
        var recipient = await _dbContext.Recipients
            .FirstOrDefaultAsync(r => r.Id == recipientId && r.UserId == userId, cancellationToken);

        if (recipient == null) return false;

        _dbContext.Recipients.Remove(recipient);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Recipient {RecipientId} removed by user {UserId}", recipientId, userId);
        return true;
    }

    public Task<List<BankDto>> GetSupportedBanksAsync(string countryCode, CancellationToken cancellationToken = default)
    {
        var normalized = countryCode.ToUpperInvariant().Trim();

        List<BankDto> banks = normalized switch
        {
            "NG" =>
            [
                new BankDto("044", "Access Bank", "NG", "NGN"),
                new BankDto("057", "Zenith Bank", "NG", "NGN"),
                new BankDto("058", "Guaranty Trust Bank (GTBank)", "NG", "NGN"),
                new BankDto("011", "First Bank of Nigeria", "NG", "NGN"),
                new BankDto("033", "United Bank for Africa (UBA)", "NG", "NGN"),
                new BankDto("032", "Union Bank of Nigeria", "NG", "NGN"),
                new BankDto("214", "First City Monument Bank (FCMB)", "NG", "NGN"),
                new BankDto("070", "Fidelity Bank", "NG", "NGN"),
                new BankDto("221", "Stanbic IBTC Bank", "NG", "NGN"),
                new BankDto("232", "Sterling Bank", "NG", "NGN"),
                new BankDto("035", "Wema Bank / ALAT", "NG", "NGN"),
                new BankDto("50211", "Kuda Microfinance Bank", "NG", "NGN"),
                new BankDto("999992", "OPay Digital Services", "NG", "NGN"),
                new BankDto("999991", "PalmPay", "NG", "NGN"),
                new BankDto("082", "Keystone Bank", "NG", "NGN"),
                new BankDto("301", "Jaiz Bank", "NG", "NGN")
            ],
            "KE" =>
            [
                new BankDto("MPESA", "Safaricom M-PESA", "KE", "KES"),
                new BankDto("068", "Equity Bank", "KE", "KES"),
                new BankDto("001", "Kenya Commercial Bank (KCB)", "KE", "KES"),
                new BankDto("011", "Co-operative Bank of Kenya", "KE", "KES"),
                new BankDto("031", "Absa Bank Kenya", "KE", "KES"),
                new BankDto("002", "Standard Chartered Kenya", "KE", "KES")
            ],
            "GH" =>
            [
                new BankDto("MTN_GH", "MTN Mobile Money Ghana", "GH", "GHS"),
                new BankDto("VOD_GH", "Telecel Cash Ghana", "GH", "GHS"),
                new BankDto("030100", "GCB Bank", "GH", "GHS"),
                new BankDto("020100", "Ecobank Ghana", "GH", "GHS")
            ],
            _ => []
        };

        return Task.FromResult(banks);
    }
}
