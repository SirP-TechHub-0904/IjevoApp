using Ijevo.Application.DTOs.Plaid;

namespace Ijevo.Application.Interfaces;

public interface IPlaidService
{
    Task<CreateLinkTokenResponseDto> CreateLinkTokenAsync(
        string userId,
        string? redirectUri = null,
        string? paymentId = null,
        CancellationToken cancellationToken = default);

    Task<(string ItemId, string AccessToken)> ExchangePublicTokenAsync(
        string publicToken,
        CancellationToken cancellationToken = default);

    Task<List<PlaidAccountDetailsDto>> GetAccountsWithBalanceAsync(
        string accessToken,
        List<string>? accountIds = null,
        CancellationToken cancellationToken = default);

    Task<PlaidBalanceCheckResultDto> VerifySufficientFundsAsync(
        string accessToken,
        string accountId,
        decimal requiredAmount,
        CancellationToken cancellationToken = default);

    Task<CreatePaymentRecipientResponseDto> CreatePaymentRecipientAsync(
        CreatePaymentRecipientRequestDto request,
        CancellationToken cancellationToken = default);

    Task<CreatePaymentResponseDto> CreatePaymentAsync(
        CreatePaymentRequestDto request,
        CancellationToken cancellationToken = default);

    Task<string> GetPaymentStatusAsync(
        string paymentId,
        CancellationToken cancellationToken = default);
}
