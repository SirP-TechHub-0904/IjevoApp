using Ijevo.Application.DTOs.Admin;
using Ijevo.Application.DTOs.Transfers;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class AdminService : IAdminService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<AdminService> _logger;

    public AdminService(IApplicationDbContext dbContext, ILogger<AdminService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<AdminAnalyticsSummaryDto> GetAnalyticsSummaryAsync(CancellationToken cancellationToken = default)
    {
        var transfers = await _dbContext.Transfers.ToListAsync(cancellationToken);
        var usersCount = await _dbContext.Users.CountAsync(cancellationToken);

        decimal totalVolume = transfers.Sum(t => t.SendAmount);
        int totalTransfers = transfers.Count;
        int completedTransfers = transfers.Count(t => t.Status == TransferStatus.Completed || t.Status == TransferStatus.PaymentReceived || t.Status == TransferStatus.Disbursing);
        decimal completionRate = totalTransfers > 0 ? Math.Round((decimal)completedTransfers / totalTransfers * 100, 2) : 100.00m;

        var today = DateTime.UtcNow.Date;
        var todayTransfers = transfers.Where(t => t.CreatedAtUtc.Date == today).ToList();
        decimal todayVolume = todayTransfers.Sum(t => t.SendAmount);
        int todayCount = todayTransfers.Count;

        var topCorridors = transfers
            .GroupBy(t => $"{t.SendCurrency} → {t.PayoutCurrency}")
            .Select(g => new CorridorVolumeDto(g.Key, g.Sum(x => x.SendAmount), g.Count()))
            .OrderByDescending(x => x.VolumeGbp)
            .Take(5)
            .ToList();

        if (topCorridors.Count == 0)
        {
            topCorridors.Add(new CorridorVolumeDto("GBP → NGN", 0.00m, 0));
        }

        return new AdminAnalyticsSummaryDto(
            totalVolume,
            totalTransfers,
            usersCount,
            completionRate,
            todayVolume,
            todayCount,
            topCorridors
        );
    }

    public async Task<List<AdminUserDto>> GetAllUsersAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .OrderByDescending(u => u.CreatedAtUtc)
            .Select(u => new AdminUserDto(
                u.Id,
                u.Email,
                u.FirstName,
                u.LastName,
                u.PhoneNumber,
                u.Role.ToString(),
                u.KycStatus.ToString(),
                u.CountryOfResidence,
                u.IsEmailConfirmed,
                u.AccessFailedCount,
                u.LockoutCount,
                u.LockoutEndUtc.HasValue && u.LockoutEndUtc.Value > DateTimeOffset.UtcNow,
                u.IsSuspended,
                u.SuspensionReason,
                u.CreatedAtUtc,
                u.LastLoginAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AdminUserDto>> GetKycQueueAsync(CancellationToken cancellationToken = default)
    {
        return await _dbContext.Users
            .Where(u => u.KycStatus == KycStatus.Pending || u.KycStatus == KycStatus.Unverified)
            .OrderByDescending(u => u.CreatedAtUtc)
            .Select(u => new AdminUserDto(
                u.Id,
                u.Email,
                u.FirstName,
                u.LastName,
                u.PhoneNumber,
                u.Role.ToString(),
                u.KycStatus.ToString(),
                u.CountryOfResidence,
                u.IsEmailConfirmed,
                u.AccessFailedCount,
                u.LockoutCount,
                u.LockoutEndUtc.HasValue && u.LockoutEndUtc.Value > DateTimeOffset.UtcNow,
                u.IsSuspended,
                u.SuspensionReason,
                u.CreatedAtUtc,
                u.LastLoginAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ReviewKycAsync(Guid userId, AdminKycReviewRequestDto request, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null) return false;

        if (Enum.TryParse<KycStatus>(request.Status, true, out var newStatus))
        {
            user.KycStatus = newStatus;
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("KYC review completed for user {UserId}: new status {Status}", userId, newStatus);
            return true;
        }

        return false;
    }

    public async Task<List<TransferDto>> GetAllTransfersAsync(string? status = null, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.Transfers
            .Include(t => t.Recipient)
            .Include(t => t.Quote)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<TransferStatus>(status, true, out var filterStatus))
        {
            query = query.Where(t => t.Status == filterStatus);
        }

        return await query
            .OrderByDescending(t => t.CreatedAtUtc)
            .Select(t => new TransferDto(
                t.Id,
                t.ReferenceNumber,
                t.Recipient.FullName,
                t.Recipient.DestinationCountryCode,
                t.SendAmount,
                t.SendCurrency,
                t.PayoutAmount,
                t.PayoutCurrency,
                t.Quote.AppliedExchangeRate,
                t.Quote.TransferFee,
                t.Status.ToString(),
                t.PaymentMethod.ToString(),
                t.Recipient.BankName,
                t.Recipient.AccountNumber,
                t.CreatedAtUtc,
                t.PaidAtUtc,
                t.DisbursedAtUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> SetUserLockoutAsync(Guid userId, bool lockout, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null) return false;

        user.LockoutEndUtc = lockout ? DateTimeOffset.UtcNow.AddYears(10) : null;
        if (!lockout)
        {
            user.AccessFailedCount = 0;
            user.LockoutCount = 0;
            user.IsSuspended = false;
            user.SuspendedAtUtc = null;
            user.SuspensionReason = null;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("User {UserId} lockout set to {Lockout}", userId, lockout);
        return true;
    }

    public async Task<bool> UnlockUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await SetUserLockoutAsync(userId, false, cancellationToken);
    }

    public async Task<List<LoginAttemptDto>> GetLoginAttemptsAsync(string? email = null, bool? isSuccess = null, int take = 100, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.LoginAttempts.AsQueryable();

        if (!string.IsNullOrWhiteSpace(email))
        {
            var normalized = email.Trim().ToLowerInvariant();
            query = query.Where(l => l.AttemptedEmail.ToLower().Contains(normalized));
        }

        if (isSuccess.HasValue)
        {
            query = query.Where(l => l.IsSuccess == isSuccess.Value);
        }

        return await query
            .OrderByDescending(l => l.TimestampUtc)
            .Take(take)
            .Select(l => new LoginAttemptDto(
                l.Id,
                l.UserId,
                l.AttemptedEmail,
                l.IsSuccess,
                l.FailureReason,
                l.IpAddress,
                l.UserAgent,
                l.TimestampUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AuditLogDto>> GetAuditLogsAsync(string? entityName = null, CancellationToken cancellationToken = default)
    {
        var query = _dbContext.AuditLogs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(entityName))
        {
            query = query.Where(a => a.EntityName == entityName);
        }

        return await query
            .OrderByDescending(a => a.TimestampUtc)
            .Take(100)
            .Select(a => new AuditLogDto(
                a.Id,
                a.EntityName,
                a.EntityId,
                a.Action,
                a.UserEmail,
                a.ChangesJson,
                a.TimestampUtc
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> SetUserRoleAsync(Guid userId, string newRole, CancellationToken cancellationToken = default)
    {
        var user = await _dbContext.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null) return false;

        if (Enum.TryParse<UserRole>(newRole, true, out var role))
        {
            user.Role = role;
            // Rotate SecurityStamp to invalidate old token with outdated role
            user.SecurityStamp = Guid.NewGuid().ToString("N");
            await _dbContext.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("Role for user {UserId} successfully updated to {Role}", userId, role);
            return true;
        }

        return false;
    }
}
