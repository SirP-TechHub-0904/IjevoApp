namespace Ijevo.Application.DTOs.Plaid;

public record CreateLinkTokenRequestDto(
    string? RedirectUri = null,
    string? PaymentId = null
);

public record CreateLinkTokenResponseDto(
    string LinkToken,
    DateTime Expiration,
    string RequestId
);

public record ExchangePublicTokenRequestDto(
    string PublicToken,
    string? InstitutionId = null,
    string? InstitutionName = null
);

public record ExchangePublicTokenResponseDto(
    string ItemId,
    List<PlaidAccountDetailsDto> Accounts
);
