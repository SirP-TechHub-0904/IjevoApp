using Ijevo.Domain.Enums;

namespace Ijevo.Application.DTOs.Auth;

public record RegisterRequestDto(
    string Email,
    string Password,
    string FirstName,
    string LastName,
    string PhoneNumber,
    string CountryOfResidence = "GB",
    string? ReferralCode = null
);

public record VerifyOtpRequestDto(
    string Email,
    string Code,
    OtpPurpose Purpose = OtpPurpose.EmailVerification
);

public record ResendOtpRequestDto(
    string Email,
    OtpPurpose Purpose = OtpPurpose.EmailVerification
);

public record LoginRequestDto(
    string Email,
    string Password
);

public record RefreshTokenRequestDto(
    string AccessToken,
    string RefreshToken
);

public record ForgotPasswordRequestDto(
    string Email
);

public record ResetPasswordRequestDto(
    string Email,
    string Code,
    string NewPassword
);

public record ChangePasswordRequestDto(
    string CurrentPassword,
    string NewPassword
);

public record RevokeTokenRequestDto(
    string RefreshToken
);

public record UserProfileDto(
    Guid Id,
    string Email,
    string FirstName,
    string LastName,
    string PhoneNumber,
    string Role,
    string KycStatus,
    string CountryOfResidence,
    bool IsEmailConfirmed,
    bool TwoFactorEnabled,
    DateTime CreatedAtUtc,
    string ReferralCode = "",
    decimal ReferralEarningsGbp = 0m,
    bool HasTransactionPin = false
);

public record AuthResponseDto(
    bool Success,
    string Message,
    string? AccessToken = null,
    string? RefreshToken = null,
    DateTime? ExpiresAtUtc = null,
    UserProfileDto? User = null
);
