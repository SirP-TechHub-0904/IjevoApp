using Ijevo.Application.DTOs.Wallets;

namespace Ijevo.Application.Interfaces;

public interface IWalletService
{
    Task<List<WalletDto>> GetUserWalletsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<WalletDto?> GetWalletByCurrencyAsync(Guid userId, string currency, CancellationToken cancellationToken = default);
    Task<WalletDto> CreateWalletAsync(Guid userId, string currency, CancellationToken cancellationToken = default);
    Task<WalletDto> DepositAsync(Guid userId, DepositRequestDto request, CancellationToken cancellationToken = default);
    Task<WalletDto> ConvertCurrencyAsync(Guid userId, ConvertCurrencyRequestDto request, CancellationToken cancellationToken = default);
    Task<List<WalletTransactionDto>> GetWalletTransactionsAsync(Guid userId, Guid? walletId = null, CancellationToken cancellationToken = default);
}
