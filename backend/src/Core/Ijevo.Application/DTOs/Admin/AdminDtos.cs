namespace Ijevo.Application.DTOs.Admin;

public record AdminAnalyticsSummaryDto(
    decimal TotalVolumeGbp,
    int TotalTransfersCount,
    int ActiveUsersCount,
    decimal CompletedRatePercent,
    decimal TodayVolumeGbp,
    int TodayTransfersCount,
    List<CorridorVolumeDto> TopCorridors
);

public record CorridorVolumeDto(
    string Corridor,
    decimal VolumeGbp,
    int TransferCount
);

public record AdminUserDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string PhoneNumber,
    string Role,
    string KycStatus,
    string CountryOfResidence,
    bool IsEmailConfirmed,
    int AccessFailedCount,
    int LockoutCount,
    bool IsLockedOut,
    bool IsSuspended,
    string? SuspensionReason,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc
);

public record LoginAttemptDto(
    Guid Id,
    Guid? UserId,
    string AttemptedEmail,
    bool IsSuccess,
    string? FailureReason,
    string? IpAddress,
    string? UserAgent,
    DateTime TimestampUtc
);

public record AdminKycReviewRequestDto(
    string Status, // Verified or Rejected
    string? ReviewNote = null
);

public record AuditLogDto(
    Guid Id,
    string EntityName,
    string EntityId,
    string Action,
    string? UserEmail,
    string? ChangesJson,
    DateTime TimestampUtc
);
