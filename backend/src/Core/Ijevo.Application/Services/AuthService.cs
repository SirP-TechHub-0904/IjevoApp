using Ijevo.Application.DTOs.Auth;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Ijevo.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class AuthService : IAuthService
{
    private readonly IApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IOtpService _otpService;
    private readonly ITokenService _tokenService;
    private readonly INotificationService _notificationService;
    private readonly IReferralService _referralService;
    private readonly JwtTokenOptions _jwtOptions;
    private readonly ILogger<AuthService> _logger;

    public AuthService(
        IApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IOtpService otpService,
        ITokenService tokenService,
        INotificationService notificationService,
        IReferralService referralService,
        JwtTokenOptions jwtOptions,
        ILogger<AuthService> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _otpService = otpService;
        _tokenService = tokenService;
        _notificationService = notificationService;
        _referralService = referralService;
        _jwtOptions = jwtOptions;
        _logger = logger;
    }

    public async Task<AuthResponseDto> RegisterAsync(
        RegisterRequestDto request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var existingUser = await _context.Users
            .AnyAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (existingUser)
        {
            return new AuthResponseDto(false, "An account with this email address already exists.");
        }

        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            return new AuthResponseDto(false, "Password must be at least 8 characters long.");
        }

        var passwordHash = _passwordHasher.HashPassword(request.Password);
        var referralCode = await _referralService.GenerateUniqueReferralCodeAsync(cancellationToken);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            PhoneNumber = NormalizePhoneNumber(request.PhoneNumber),
            CountryOfResidence = string.IsNullOrWhiteSpace(request.CountryOfResidence) ? "GB" : request.CountryOfResidence.Trim().ToUpperInvariant(),
            KycStatus = KycStatus.Unverified,
            Role = UserRole.User,
            IsEmailConfirmed = false,
            ReferralCode = referralCode,
            ReferralEarningsGbp = 0m,
            CreatedAtUtc = DateTime.UtcNow
        };

        // Link referral if a valid promo / referral code was provided
        if (!string.IsNullOrWhiteSpace(request.ReferralCode))
        {
            var code = request.ReferralCode.Trim().ToUpperInvariant();
            var referrer = await _context.Users
                .FirstOrDefaultAsync(u => u.ReferralCode == code, cancellationToken);

            if (referrer != null && referrer.Id != user.Id)
            {
                user.ReferredByUserId = referrer.Id;

                var referral = new Referral
                {
                    Id = Guid.NewGuid(),
                    ReferrerId = referrer.Id,
                    ReferredUserId = user.Id,
                    Status = ReferralStatus.PendingFirstTransfer,
                    RewardAmountGbp = 20.00m,
                    FriendDiscountGbp = 5.00m,
                    CreatedAtUtc = DateTime.UtcNow
                };

                _context.Referrals.Add(referral);

                // Enqueue notification to pool for referrer
                try
                {
                    await _notificationService.EnqueueEmailAsync(
                        referrer.Id,
                        NotificationCategory.Marketing,
                        referrer.Email,
                        "Your friend joined Ijevo!",
                        $"<p>Great news, {referrer.FirstName}!</p><p>Your friend <strong>{user.FirstName} {user.LastName}</strong> just signed up using your referral code <strong>{code}</strong>.</p><p>You will receive a <strong>£20.00 bonus</strong> directly into your GBP wallet once they complete their first transfer of £50 or more.</p>",
                        cancellationToken: cancellationToken
                    );

                    await _notificationService.EnqueueAsync(
                        referrer.Id,
                        NotificationChannel.InApp,
                        NotificationCategory.Marketing,
                        referrer.Id.ToString(),
                        "Friend joined with your referral code",
                        $"{user.FirstName} {user.LastName} just signed up. You'll earn £20 when they send £50 or more!",
                        metadataJson: System.Text.Json.JsonSerializer.Serialize(new { route = "/referrals" }),
                        cancellationToken: cancellationToken
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to enqueue referral invite notification for referrer {Email}", referrer.Email);
                }
            }
        }

        _context.Users.Add(user);

        // Generate 6-digit verification code
        var otpCode = _otpService.GenerateNumericOtp(6);
        var otpHash = _otpService.HashOtp(otpCode);

        var otpEntity = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            CodeHash = otpHash,
            Purpose = OtpPurpose.EmailVerification,
            Target = normalizedEmail,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.OtpCodes.Add(otpEntity);
        await _context.SaveChangesAsync(cancellationToken);

        // Enqueue OTP to outbox pool (Background dispatcher will deliver via Email and SMS if applicable)
        try
        {
            await _notificationService.EnqueueOtpAsync(user.Id, normalizedEmail, user.PhoneNumber, otpCode, OtpPurpose.EmailVerification, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue email verification OTP for {Email}", normalizedEmail);
        }

        return new AuthResponseDto(
            true,
            "Registration successful. A 6-digit verification code has been sent to your email address.",
            User: MapToProfile(user)
        );
    }

    public async Task<AuthResponseDto> VerifyOtpAsync(
        VerifyOtpRequestDto request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Wallets)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user == null)
        {
            return new AuthResponseDto(false, "User account not found.");
        }

        var activeOtp = await _context.OtpCodes
            .Where(o => o.UserId == user.Id && o.Purpose == request.Purpose && !o.IsUsed && o.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeOtp == null)
        {
            return new AuthResponseDto(false, "Verification code has expired or is invalid. Please request a new code.");
        }

        activeOtp.Attempts++;

        var isCodeValid = _otpService.VerifyOtp(request.Code.Trim(), activeOtp.CodeHash);
        if (!isCodeValid)
        {
            if (activeOtp.Attempts >= 5)
            {
                activeOtp.IsUsed = true; // Burn code after max attempts
            }
            await _context.SaveChangesAsync(cancellationToken);
            return new AuthResponseDto(false, "Invalid verification code.");
        }

        // Code is verified
        activeOtp.IsUsed = true;

        if (request.Purpose == OtpPurpose.EmailVerification)
        {
            user.IsEmailConfirmed = true;

            // Automatically provision default wallets (GBP & NGN) if they don't exist
            EnsureDefaultWallets(user);
        }

        // Generate Access & Refresh tokens
        var accessToken = _tokenService.GenerateAccessToken(
            user.Id,
            user.Email,
            user.Role.ToString(),
            $"{user.FirstName} {user.LastName}".Trim()
        );

        var refreshTokenString = _tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenString,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenExpirationDays),
            CreatedByIp = ipAddress,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync(cancellationToken);

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes);

        return new AuthResponseDto(
            true,
            "Verification successful.",
            accessToken,
            refreshTokenString,
            expiresAtUtc,
            MapToProfile(user)
        );
    }

    public async Task<AuthResponseDto> ResendOtpAsync(
        ResendOtpRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user == null)
        {
            // Do not leak user existence
            return new AuthResponseDto(true, "If an account exists with this email, a new code has been sent.");
        }

        // Invalidate existing unused codes of same purpose
        var existingCodes = await _context.OtpCodes
            .Where(o => o.UserId == user.Id && o.Purpose == request.Purpose && !o.IsUsed)
            .ToListAsync(cancellationToken);

        foreach (var c in existingCodes)
        {
            c.IsUsed = true;
        }

        var newCode = _otpService.GenerateNumericOtp(6);
        var newHash = _otpService.HashOtp(newCode);

        var otpEntity = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            CodeHash = newHash,
            Purpose = request.Purpose,
            Target = normalizedEmail,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.OtpCodes.Add(otpEntity);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _notificationService.EnqueueOtpAsync(user.Id, normalizedEmail, user.PhoneNumber, newCode, request.Purpose, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue resend OTP for {Email}", normalizedEmail);
        }

        return new AuthResponseDto(true, "A fresh verification code has been sent to your email address.");
    }

    public async Task<AuthResponseDto> LoginAsync(
        LoginRequestDto request,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .Include(u => u.Wallets)
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user == null)
        {
            await RecordLoginAttemptAsync(null, normalizedEmail, false, "UserNotFound", ipAddress, userAgent, cancellationToken);
            return new AuthResponseDto(false, "Invalid email or password.");
        }

        // 1. Check account suspension (Permanent security lockout)
        if (user.IsSuspended)
        {
            await RecordLoginAttemptAsync(user.Id, normalizedEmail, false, "AccountSuspended", ipAddress, userAgent, cancellationToken);
            return new AuthResponseDto(false, "Your account has been suspended for security reasons. Please contact support@ijevosend.com to restore access.");
        }

        // 2. Check 15-minute temporary lockout
        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > DateTimeOffset.UtcNow)
        {
            var remainingTime = user.LockoutEndUtc.Value - DateTimeOffset.UtcNow;
            var minutesLeft = (int)Math.Max(1, Math.Ceiling(remainingTime.TotalMinutes));
            await RecordLoginAttemptAsync(user.Id, normalizedEmail, false, $"AccountLocked_{minutesLeft}m_remaining", ipAddress, userAgent, cancellationToken);
            return new AuthResponseDto(false, $"Account is temporarily locked. Please try again in {minutesLeft} minute(s).");
        }

        // 3. Verify password
        var isPasswordValid = _passwordHasher.VerifyPassword(request.Password, user.PasswordHash);
        if (!isPasswordValid)
        {
            user.AccessFailedCount++;
            string failureReason;
            string returnMessage;

            if (user.AccessFailedCount >= 3)
            {
                user.LockoutCount++;
                user.AccessFailedCount = 0; // Reset consecutive failed attempts for next lockout cycle

                if (user.LockoutCount >= 3)
                {
                    // ESCALATE TO SUSPENSION: 3 Lockouts of 15 min triggered!
                    user.IsSuspended = true;
                    user.SuspendedAtUtc = DateTime.UtcNow;
                    user.SuspensionReason = "Account suspended following 3 consecutive 15-minute lockouts (repeated brute-force defense).";
                    user.LockoutEndUtc = null;
                    user.SecurityStamp = Guid.NewGuid().ToString("N");

                    // Invalidate all active refresh tokens immediately
                    var activeTokens = await _context.RefreshTokens
                        .Where(r => r.UserId == user.Id && !r.IsRevoked)
                        .ToListAsync(cancellationToken);
                    foreach (var t in activeTokens)
                    {
                        t.IsRevoked = true;
                        t.RevokedAtUtc = DateTime.UtcNow;
                    }

                    failureReason = "AccountSuspended_MaxLockoutsExceeded";
                    returnMessage = "Your account has been suspended due to repeated failed login attempts. Please contact support@ijevosend.com.";

                    try
                    {
                        await _notificationService.EnqueueEmailAsync(
                            user.Id,
                            NotificationCategory.Security,
                            user.Email,
                            "Account Suspended",
                            $"<p>Dear {user.FirstName},</p><p>Your Ijevo account has been suspended following repeated failed login attempts from IP <strong>{ipAddress ?? "unknown"}</strong>.</p><p>If this was not you, your account may be under attack. Please contact <a href=\"mailto:support@ijevosend.com\">support@ijevosend.com</a> to verify your identity and restore access.</p>",
                            cancellationToken: cancellationToken
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to enqueue account suspension email for {Email}", user.Email);
                    }
                }
                else
                {
                    // Trigger 15-minute lockout
                    user.LockoutEndUtc = DateTimeOffset.UtcNow.AddMinutes(15);
                    failureReason = $"LockoutTriggered_Cycle_{user.LockoutCount}_of_3";
                    returnMessage = $"Account locked for 15 minutes due to 3 consecutive failed login attempts (Lockout {user.LockoutCount} of 3).";

                    try
                    {
                        await _notificationService.EnqueueEmailAsync(
                            user.Id,
                            NotificationCategory.Security,
                            user.Email,
                            "Temporary Account Lockout (15 min)",
                            $"<p>Dear {user.FirstName},</p><p>We detected 3 consecutive failed login attempts on your Ijevo account from IP <strong>{ipAddress ?? "unknown"}</strong>.</p><p>For your security, your account has been temporarily locked for 15 minutes.</p><p><strong>Note:</strong> Reaching 3 lockout cycles will permanently suspend the account.</p>",
                            cancellationToken: cancellationToken
                        );
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Failed to enqueue account lockout email for {Email}", user.Email);
                    }
                }
            }
            else
            {
                var attemptsRemaining = 3 - user.AccessFailedCount;
                failureReason = $"InvalidPassword_Attempt_{user.AccessFailedCount}_of_3";
                returnMessage = $"Invalid email or password. You have {attemptsRemaining} attempt(s) remaining before a 15-minute lockout.";
            }

            await _context.SaveChangesAsync(cancellationToken);
            await RecordLoginAttemptAsync(user.Id, normalizedEmail, false, failureReason, ipAddress, userAgent, cancellationToken);
            return new AuthResponseDto(false, returnMessage);
        }

        // Check email confirmation
        if (!user.IsEmailConfirmed)
        {
            await RecordLoginAttemptAsync(user.Id, normalizedEmail, false, "EmailNotConfirmed", ipAddress, userAgent, cancellationToken);
            return new AuthResponseDto(
                false,
                "Your email address is not verified. Please verify your email before logging in.",
                User: MapToProfile(user)
            );
        }

        // Reset lockout counters on success
        user.AccessFailedCount = 0;
        user.LockoutCount = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAtUtc = DateTime.UtcNow;

        await RecordLoginAttemptAsync(user.Id, normalizedEmail, true, null, ipAddress, userAgent, cancellationToken);

        // Ensure default wallets
        EnsureDefaultWallets(user);

        // Issue tokens
        var accessToken = _tokenService.GenerateAccessToken(
            user.Id,
            user.Email,
            user.Role.ToString(),
            $"{user.FirstName} {user.LastName}".Trim()
        );

        var refreshTokenString = _tokenService.GenerateRefreshToken();
        var refreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = refreshTokenString,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenExpirationDays),
            CreatedByIp = ipAddress,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.RefreshTokens.Add(refreshToken);
        await _context.SaveChangesAsync(cancellationToken);

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes);

        return new AuthResponseDto(
            true,
            "Login successful.",
            accessToken,
            refreshTokenString,
            expiresAtUtc,
            MapToProfile(user)
        );
    }

    public async Task<AuthResponseDto> RefreshTokenAsync(
        RefreshTokenRequestDto request,
        string? ipAddress = null,
        CancellationToken cancellationToken = default)
    {
        var existingToken = await _context.RefreshTokens
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken, cancellationToken);

        if (existingToken == null || !existingToken.IsActive)
        {
            return new AuthResponseDto(false, "Invalid or expired refresh token.");
        }

        var user = existingToken.User;

        // Rotate Refresh Token
        var newRefreshTokenString = _tokenService.GenerateRefreshToken();
        existingToken.IsRevoked = true;
        existingToken.RevokedAtUtc = DateTime.UtcNow;
        existingToken.ReplacedByToken = newRefreshTokenString;

        var newRefreshToken = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Token = newRefreshTokenString,
            ExpiresAtUtc = DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenExpirationDays),
            CreatedByIp = ipAddress,
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.RefreshTokens.Add(newRefreshToken);

        var accessToken = _tokenService.GenerateAccessToken(
            user.Id,
            user.Email,
            user.Role.ToString(),
            $"{user.FirstName} {user.LastName}".Trim()
        );

        await _context.SaveChangesAsync(cancellationToken);

        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes);

        return new AuthResponseDto(
            true,
            "Token refreshed successfully.",
            accessToken,
            newRefreshTokenString,
            expiresAtUtc,
            MapToProfile(user)
        );
    }

    public async Task<bool> RevokeTokenAsync(
        RevokeTokenRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var token = await _context.RefreshTokens
            .FirstOrDefaultAsync(r => r.Token == request.RefreshToken, cancellationToken);

        if (token == null || token.IsRevoked)
            return false;

        token.IsRevoked = true;
        token.RevokedAtUtc = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<AuthResponseDto> ForgotPasswordAsync(
        ForgotPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        // Always return generic message to prevent account enumeration
        if (user == null)
        {
            return new AuthResponseDto(true, "If an account exists with this email, a password reset code has been sent.");
        }

        // Invalidate old reset OTPs
        var oldOtps = await _context.OtpCodes
            .Where(o => o.UserId == user.Id && o.Purpose == OtpPurpose.PasswordReset && !o.IsUsed)
            .ToListAsync(cancellationToken);

        foreach (var o in oldOtps)
        {
            o.IsUsed = true;
        }

        var resetOtp = _otpService.GenerateNumericOtp(6);
        var resetHash = _otpService.HashOtp(resetOtp);

        var otpEntity = new OtpCode
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            CodeHash = resetHash,
            Purpose = OtpPurpose.PasswordReset,
            Target = normalizedEmail,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.OtpCodes.Add(otpEntity);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _notificationService.EnqueueOtpAsync(user?.Id, normalizedEmail, user?.PhoneNumber, resetOtp, OtpPurpose.PasswordReset, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue password reset OTP for {Email}", normalizedEmail);
        }

        return new AuthResponseDto(true, "If an account exists with this email, a password reset code has been sent.");
    }

    public async Task<AuthResponseDto> ResetPasswordAsync(
        ResetPasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = request.Email.Trim().ToLowerInvariant();

        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Email.ToLower() == normalizedEmail, cancellationToken);

        if (user == null)
        {
            return new AuthResponseDto(false, "Invalid request.");
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
        {
            return new AuthResponseDto(false, "New password must be at least 8 characters long.");
        }

        var activeOtp = await _context.OtpCodes
            .Where(o => o.UserId == user.Id && o.Purpose == OtpPurpose.PasswordReset && !o.IsUsed && o.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (activeOtp == null)
        {
            return new AuthResponseDto(false, "Reset code has expired or is invalid.");
        }

        activeOtp.Attempts++;

        var isOtpValid = _otpService.VerifyOtp(request.Code.Trim(), activeOtp.CodeHash);
        if (!isOtpValid)
        {
            if (activeOtp.Attempts >= 5)
            {
                activeOtp.IsUsed = true;
            }
            await _context.SaveChangesAsync(cancellationToken);
            return new AuthResponseDto(false, "Invalid reset code.");
        }

        activeOtp.IsUsed = true;

        // Update password & security stamp
        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");
        user.AccessFailedCount = 0;
        user.LockoutEndUtc = null;

        // Revoke all refresh tokens for this user for security
        var userTokens = await _context.RefreshTokens
            .Where(r => r.UserId == user.Id && !r.IsRevoked)
            .ToListAsync(cancellationToken);

        foreach (var t in userTokens)
        {
            t.IsRevoked = true;
            t.RevokedAtUtc = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync(cancellationToken);

        return new AuthResponseDto(true, "Password has been successfully reset. Please log in with your new password.");
    }

    public async Task<AuthResponseDto> ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user == null)
        {
            return new AuthResponseDto(false, "User not found.");
        }

        if (string.IsNullOrWhiteSpace(request.CurrentPassword))
        {
            return new AuthResponseDto(false, "Current password is required.");
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
        {
            return new AuthResponseDto(false, "New password must be at least 8 characters long.");
        }

        var isCurrentValid = _passwordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash);
        if (!isCurrentValid)
        {
            return new AuthResponseDto(false, "Current password is incorrect.");
        }

        if (_passwordHasher.VerifyPassword(request.NewPassword, user.PasswordHash))
        {
            return new AuthResponseDto(false, "New password cannot be the same as your current password.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(request.NewPassword);
        user.SecurityStamp = Guid.NewGuid().ToString("N");

        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _notificationService.EnqueueEmailAsync(
                user.Id,
                NotificationCategory.Security,
                user.Email,
                "Password Changed Successfully - Ijevo Send",
                $"Hello {user.FirstName},<br><br>Your password for your Ijevo Send account was recently changed. If you did not make this change, please contact support immediately.",
                null,
                cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send password changed notification to {Email}", user.Email);
        }

        return new AuthResponseDto(true, "Password changed successfully.");
    }

    public async Task<UserProfileDto?> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        return user != null ? MapToProfile(user) : null;
    }

    private void EnsureDefaultWallets(User user)
    {
        // 1. GBP Wallet (Primary Ijevo Send currency)
        if (!user.Wallets.Any(w => w.Currency == "GBP"))
        {
            var gbpWallet = new Wallet
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Currency = "GBP",
                Balance = 0.00m,
                LockedBalance = 0.00m,
                IsActive = true,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _context.Wallets.Add(gbpWallet);
        }

        // 2. NGN Wallet (Primary destination payout currency)
        if (!user.Wallets.Any(w => w.Currency == "NGN"))
        {
            var ngnWallet = new Wallet
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Currency = "NGN",
                Balance = 0.00m,
                LockedBalance = 0.00m,
                IsActive = true,
                UpdatedAtUtc = DateTime.UtcNow
            };
            _context.Wallets.Add(ngnWallet);
        }
    }

    private static UserProfileDto MapToProfile(User user) => new(
        user.Id,
        user.Email,
        user.FirstName,
        user.LastName,
        user.PhoneNumber,
        user.Role.ToString(),
        user.KycStatus.ToString(),
        user.CountryOfResidence,
        user.IsEmailConfirmed,
        user.TwoFactorEnabled,
        user.CreatedAtUtc,
        user.ReferralCode ?? string.Empty,
        user.ReferralEarningsGbp,
        user.HasTransactionPin
    );

    public async Task<(bool Success, string Message)> DeleteAccountAsync(Guid userId, string? reason = null, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .Include(u => u.Wallets)
            .Include(u => u.Transfers)
            .Include(u => u.RefreshTokens)
            .Include(u => u.LinkedBankAccounts)
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

        if (user == null)
            return (false, "User account not found.");

        // 1. Check for remaining wallet balance
        var remainingBalance = user.Wallets.Where(w => w.IsActive).Sum(w => w.Balance);
        if (remainingBalance > 0)
        {
            return (false, $"Cannot close account with remaining wallet funds. Please withdraw or transfer your balance first.");
        }

        // 2. Check for in-flight active transfers
        var hasInFlightTransfers = user.Transfers.Any(t =>
            t.Status == TransferStatus.PendingPayment ||
            t.Status == TransferStatus.PaymentProcessing ||
            t.Status == TransferStatus.PaymentReceived ||
            t.Status == TransferStatus.Disbursing);

        if (hasInFlightTransfers)
        {
            return (false, "Cannot close account while you have active money transfers in progress. Please wait for completion or cancel pending transfers.");
        }

        // 3. Anonymize PII and alias email with GUID + timestamp to free original email for re-registration
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var originalEmail = user.Email;

        user.Email = $"{user.Id}@deleted_{timestamp}.ijevo";
        user.PhoneNumber = string.Empty;
        user.FirstName = "Deleted";
        user.LastName = "User";
        user.IdentificationNumber = null;
        user.PasswordHash = Guid.NewGuid().ToString("N");
        user.SecurityStamp = Guid.NewGuid().ToString("N"); // Invalidates all JWT access tokens immediately
        user.IsDeleted = true;
        user.DeletedAtUtc = DateTime.UtcNow;
        user.DeletionReason = string.IsNullOrWhiteSpace(reason) ? "Customer requested account closure via mobile app" : reason.Trim();

        // 4. Revoke all active refresh tokens
        foreach (var token in user.RefreshTokens.Where(t => t.IsActive))
        {
            token.IsRevoked = true;
            token.RevokedAtUtc = DateTime.UtcNow;
        }

        // 5. Deactivate linked bank accounts
        foreach (var bank in user.LinkedBankAccounts.Where(b => b.IsActive))
        {
            bank.IsActive = false;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} ({OriginalEmail}) soft-deleted and anonymized as {AnonymizedEmail}",
            userId, originalEmail, user.Email);

        return (true, "Account has been successfully closed and personal details anonymized.");
    }

    private async Task RecordLoginAttemptAsync(
        Guid? userId,
        string attemptedEmail,
        bool isSuccess,
        string? failureReason,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        try
        {
            var attempt = new LoginAttempt
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                AttemptedEmail = attemptedEmail,
                IsSuccess = isSuccess,
                FailureReason = failureReason,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                TimestampUtc = DateTime.UtcNow
            };

            _context.LoginAttempts.Add(attempt);
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to record login attempt for email {Email}", attemptedEmail);
        }
    }

    private static string NormalizePhoneNumber(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        var cleaned = raw.Trim().Replace(" ", "").Replace("-", "");
        // If phone has a + followed by country code and an extra 0 (e.g., +44079... or +23408...)
        var match = System.Text.RegularExpressions.Regex.Match(cleaned, @"^(\+[1-9]\d{0,2})0(\d+)$");
        if (match.Success)
        {
            cleaned = $"{match.Groups[1].Value}{match.Groups[2].Value}";
        }
        return cleaned;
    }
}
