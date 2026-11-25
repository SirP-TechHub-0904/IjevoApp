namespace Ijevo.Application.DTOs.Plaid;

public record CreatePaymentRecipientRequestDto(
    string Name,
    string? Iban = null,
    string? Bban = null, // UK sort code + account number
    string? SortCode = null,
    string? AccountNumber = null
);

public record CreatePaymentRecipientResponseDto(
    string RecipientId,
    string RequestId
);

public record CreatePaymentRequestDto(
    string RecipientId,
    string Reference,
    decimal Amount,
    string Currency = "GBP"
);

public record CreatePaymentResponseDto(
    string PaymentId,
    string Status, // INPUT_NEEDED, PROCESSING, INITIATED, COMPLETED, FAILED
    string Reference,
    decimal Amount,
    string Currency,
    DateTime CreatedAtUtc
);
