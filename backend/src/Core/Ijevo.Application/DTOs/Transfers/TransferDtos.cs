using Ijevo.Domain.Enums;

namespace Ijevo.Application.DTOs.Transfers;

public record QuoteRequestDto(
    string SourceCurrency,
    string DestinationCurrency,
    decimal SourceAmount
);

public record QuoteResponseDto(
    Guid QuoteId,
    string SourceCurrency,
    string DestinationCurrency,
    decimal SourceAmount,
    decimal DestinationAmount,
    decimal MarketRate,
    decimal AppliedRate,
    decimal TransferFee,
    DateTime ExpiresAtUtc
);

public record CreateTransferRequestDto(
    Guid RecipientId,
    Guid QuoteId,
    PaymentMethodType PaymentMethod,
    string? PaymentReference = null,
    string? TransactionPin = null
);

public record TransferDto(
    Guid Id,
    string ReferenceNumber,
    string RecipientName,
    string DestinationCountry,
    decimal SendAmount,
    string SendCurrency,
    decimal PayoutAmount,
    string PayoutCurrency,
    decimal ExchangeRate,
    decimal Fee,
    string Status,
    string PaymentMethod,
    string? PayoutBankName,
    string? PayoutAccountNumber,
    DateTime CreatedAtUtc,
    DateTime? PaidAtUtc,
    DateTime? DisbursedAtUtc
);
