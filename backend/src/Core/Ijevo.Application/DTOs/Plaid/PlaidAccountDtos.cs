namespace Ijevo.Application.DTOs.Plaid;

public record PlaidAccountDetailsDto(
    string AccountId,
    string Name,
    string? Mask,
    string? Type,
    string? Subtype,
    string Currency,
    decimal? AvailableBalance,
    decimal? CurrentBalance
);

public record PlaidBalanceCheckResultDto(
    string AccountId,
    string Name,
    decimal? AvailableBalance,
    decimal? CurrentBalance,
    string Currency,
    bool HasSufficientFunds
);
