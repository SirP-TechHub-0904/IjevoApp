using Ijevo.Application.DTOs.Recipients;

namespace Ijevo.Application.Interfaces;

public interface IRecipientService
{
    Task<List<RecipientDto>> GetUserRecipientsAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<RecipientDto?> GetRecipientByIdAsync(Guid userId, Guid recipientId, CancellationToken cancellationToken = default);
    Task<RecipientDto> CreateRecipientAsync(Guid userId, CreateRecipientRequestDto request, CancellationToken cancellationToken = default);
    Task<bool> DeleteRecipientAsync(Guid userId, Guid recipientId, CancellationToken cancellationToken = default);
    Task<List<BankDto>> GetSupportedBanksAsync(string countryCode, CancellationToken cancellationToken = default);
}
