namespace Ijevo.Application.DTOs.Wallets;

public record WalletDto(
    Guid Id,
    string Currency,
    decimal Balance,
    decimal LockedBalance,
    decimal AvailableBalance,
    bool IsActive,
    DateTime UpdatedAtUtc
);

public record DepositRequestDto(
    string Currency,
    decimal Amount,
    string? LinkedBankAccountId = null,
    string? Reference = null
);

public record ConvertCurrencyRequestDto(
    string SourceCurrency,
    string TargetCurrency,
    decimal SourceAmount
);

public record WalletTransactionDto(
    Guid Id,
    Guid WalletId,
    string Currency,
    string Reference,
    string Type,
    decimal Amount,
    decimal BalanceBefore,
    decimal BalanceAfter,
    string Description,
    DateTime CreatedAtUtc
);
