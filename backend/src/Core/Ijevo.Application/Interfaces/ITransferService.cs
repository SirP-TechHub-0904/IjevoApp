using Ijevo.Application.DTOs.Transfers;

namespace Ijevo.Application.Interfaces;

public interface ITransferService
{
    Task<QuoteResponseDto> CreateQuoteAsync(QuoteRequestDto request, CancellationToken cancellationToken = default);
    Task<QuoteResponseDto?> GetQuoteByIdAsync(Guid quoteId, CancellationToken cancellationToken = default);
    Task<TransferDto> CreateTransferAsync(Guid userId, CreateTransferRequestDto request, CancellationToken cancellationToken = default);
    Task<List<TransferDto>> GetUserTransfersAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TransferDto?> GetTransferByIdAsync(Guid userId, Guid transferId, CancellationToken cancellationToken = default);
}
