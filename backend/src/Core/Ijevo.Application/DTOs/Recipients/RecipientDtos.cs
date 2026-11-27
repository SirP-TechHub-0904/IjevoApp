using Ijevo.Domain.Enums;

namespace Ijevo.Application.DTOs.Recipients;

public record RecipientDto(
    Guid Id,
    string FullName,
    string DestinationCountryCode,
    string DestinationCurrency,
    string PayoutMethod,
    string? BankCode,
    string? BankName,
    string? AccountNumber,
    string? MobileMoneyOperator,
    string? MobileNumber,
    DateTime CreatedAtUtc
);

public record CreateRecipientRequestDto(
    string FullName,
    string DestinationCountryCode,
    string DestinationCurrency,
    PayoutMethodType PayoutMethod,
    string? BankCode,
    string? BankName,
    string? AccountNumber,
    string? MobileMoneyOperator,
    string? MobileNumber
);

public record BankDto(
    string Code,
    string Name,
    string CountryCode,
    string Currency
);
