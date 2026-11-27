using Ijevo.Application.DTOs.Admin;
using Ijevo.Application.DTOs.Transfers;

namespace Ijevo.Application.Interfaces;

public interface IAdminService
{
    Task<AdminAnalyticsSummaryDto> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default);
    Task<List<AdminUserDto>> GetAllUsersAsync(CancellationToken cancellationToken = default);
    Task<List<AdminUserDto>> GetKycQueueAsync(CancellationToken cancellationToken = default);
    Task<bool> ReviewKycAsync(Guid userId, AdminKycReviewRequestDto request, CancellationToken cancellationToken = default);
    Task<List<TransferDto>> GetAllTransfersAsync(string? status = null, CancellationToken cancellationToken = default);
    Task<bool> SetUserLockoutAsync(Guid userId, bool lockout, CancellationToken cancellationToken = default);
    Task<bool> UnlockUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<List<AuditLogDto>> GetAuditLogsAsync(string? entityName = null, CancellationToken cancellationToken = default);
    Task<List<LoginAttemptDto>> GetLoginAttemptsAsync(string? email = null, bool? isSuccess = null, int take = 100, CancellationToken cancellationToken = default);
    Task<bool> SetUserRoleAsync(Guid userId, string newRole, CancellationToken cancellationToken = default);
}
