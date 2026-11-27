using System.Text.RegularExpressions;
using Ijevo.Application.DTOs.Pin;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Ijevo.Shared.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class PinService : IPinService
{
    private readonly IApplicationDbContext _context;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IOtpService _otpService;
    private readonly INotificationService _notificationService;
    private readonly ILogger<PinService> _logger;

    private static readonly HashSet<string> TrivialPins = new()
    {
        "0000", "1111", "2222", "3333", "4444", "5555", "6666", "7777", "8888", "9999",
        "1234", "2345", "3456", "4567", "5678", "6789", "0123",
        "4321", "5432", "6543", "7654", "8765", "9876", "3210"
    };

    public PinService(
        IApplicationDbContext context,
        IPasswordHasher passwordHasher,
        IOtpService otpService,
        INotificationService notificationService,
        ILogger<PinService> logger)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _otpService = otpService;
        _notificationService = notificationService;
        _logger = logger;
    }

    public async Task<PinStatusDto> GetPinStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        var isLocked = user.PinLockoutEndUtc.HasValue && user.PinLockoutEndUtc.Value > DateTimeOffset.UtcNow;
        var minutesRemaining = isLocked
            ? (int)Math.Max(1, Math.Ceiling((user.PinLockoutEndUtc!.Value - DateTimeOffset.UtcNow).TotalMinutes))
            : 0;

        var attemptsRemaining = isLocked ? 0 : Math.Max(0, 3 - user.PinFailedAttempts);

        return new PinStatusDto(
            HasPin: user.HasTransactionPin,
            IsLocked: isLocked,
            AttemptsRemaining: attemptsRemaining,
            LockoutMinutesRemaining: minutesRemaining
        );
    }

    public async Task<(bool Success, string Message)> SetPinAsync(
        Guid userId,
        SetPinRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        if (user.HasTransactionPin)
        {
            return (false, "Transaction PIN is already configured. Use Change PIN or Reset PIN instead.");
        }

        var validationError = ValidatePinFormat(request.Pin);
        if (validationError != null)
        {
            return (false, validationError);
        }

        user.TransactionPinHash = _passwordHasher.HashPassword(request.Pin.Trim());
        user.PinFailedAttempts = 0;
        user.PinLockoutEndUtc = null;

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("User {UserId} successfully set up their Transaction PIN.", userId);

        return (true, "Transaction PIN created successfully.");
    }

    public async Task<(bool Success, string Message)> ChangePinAsync(
        Guid userId,
        ChangePinRequestDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        if (!user.HasTransactionPin)
        {
            return (false, "No Transaction PIN is currently set. Please create a PIN first.");
        }

        // Verify current PIN first
        var verifyResult = await VerifyPinAsync(userId, request.OldPin, cancellationToken);
        if (!verifyResult.Success)
        {
            return (false, verifyResult.Message);
        }

        var validationError = ValidatePinFormat(request.NewPin);
        if (validationError != null)
        {
            return (false, validationError);
        }

        if (request.OldPin.Trim() == request.NewPin.Trim())
        {
            return (false, "New PIN cannot be the same as your current PIN.");
        }

        user.TransactionPinHash = _passwordHasher.HashPassword(request.NewPin.Trim());
        user.PinFailedAttempts = 0;
        user.PinLockoutEndUtc = null;

        await _context.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("User {UserId} successfully changed their Transaction PIN.", userId);

        return (true, "Transaction PIN updated successfully.");
    }

    public async Task<VerifyPinResponseDto> VerifyPinAsync(
        Guid userId,
        string pin,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        if (!user.HasTransactionPin)
        {
            return new VerifyPinResponseDto(false, "Transaction PIN has not been set up on this account.", 0);
        }

        // 1. Check lockout
        if (user.PinLockoutEndUtc.HasValue && user.PinLockoutEndUtc.Value > DateTimeOffset.UtcNow)
        {
            var remaining = user.PinLockoutEndUtc.Value - DateTimeOffset.UtcNow;
            var minutesLeft = (int)Math.Max(1, Math.Ceiling(remaining.TotalMinutes));
            return new VerifyPinResponseDto(false, $"Transaction PIN is temporarily locked. Try again in {minutesLeft} minute(s) or reset your PIN.", 0);
        }

        // 2. Verify PIN
        var isValid = _passwordHasher.VerifyPassword(pin.Trim(), user.TransactionPinHash!);
        if (!isValid)
        {
            user.PinFailedAttempts++;

            if (user.PinFailedAttempts >= 3)
            {
                user.PinLockoutEndUtc = DateTimeOffset.UtcNow.AddMinutes(15);
                user.PinFailedAttempts = 0;
                await _context.SaveChangesAsync(cancellationToken);

                try
                {
                    await _notificationService.EnqueueEmailAsync(
                        user.Id,
                        NotificationCategory.Security,
                        user.Email,
                        "Transaction PIN Locked",
                        $"<p>Dear {user.FirstName},</p><p>Your 4-digit Transaction PIN has been locked for 15 minutes following 3 incorrect attempts.</p><p>If you forgot your PIN, you can reset it securely in the mobile app using email OTP verification.</p>",
                        cancellationToken: cancellationToken
                    );

                    await _notificationService.EnqueueAsync(
                        user.Id,
                        NotificationChannel.InApp,
                        NotificationCategory.Security,
                        user.Id.ToString(),
                        "Transaction PIN Locked",
                        "Your Transaction PIN has been locked for 15 minutes due to 3 incorrect attempts.",
                        metadataJson: System.Text.Json.JsonSerializer.Serialize(new { route = "/pin/reset" }),
                        cancellationToken: cancellationToken
                    );
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to enqueue PIN lockout alert for {Email}", user.Email);
                }

                return new VerifyPinResponseDto(false, "Incorrect PIN. For your security, your PIN has been locked for 15 minutes.", 0);
            }

            await _context.SaveChangesAsync(cancellationToken);
            var attemptsRemaining = 3 - user.PinFailedAttempts;
            return new VerifyPinResponseDto(false, $"Incorrect PIN. {attemptsRemaining} attempt(s) remaining before a 15-minute lockout.", attemptsRemaining);
        }

        // Reset failed counters on success
        user.PinFailedAttempts = 0;
        user.PinLockoutEndUtc = null;
        await _context.SaveChangesAsync(cancellationToken);

        return new VerifyPinResponseDto(true, "Transaction PIN verified.", 3);
    }

    public async Task<(bool Success, string Message)> RequestPinResetOtpAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        // Invalidate previous unused PinReset codes
        var existingCodes = await _context.OtpCodes
            .Where(o => o.UserId == user.Id && o.Purpose == OtpPurpose.PinReset && !o.IsUsed)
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
            Purpose = OtpPurpose.PinReset,
            Target = user.Email,
            ExpiresAtUtc = DateTime.UtcNow.AddMinutes(15),
            CreatedAtUtc = DateTime.UtcNow
        };

        _context.OtpCodes.Add(otpEntity);
        await _context.SaveChangesAsync(cancellationToken);

        try
        {
            await _notificationService.EnqueueOtpAsync(user.Id, user.Email, user.PhoneNumber, newCode, OtpPurpose.PinReset, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue PIN reset OTP for {Email}", user.Email);
        }

        return (true, "A 6-digit verification code to reset your Transaction PIN has been sent to your email.");
    }

    public async Task<(bool Success, string Message)> ConfirmPinResetAsync(
        Guid userId,
        ConfirmPinResetDto request,
        CancellationToken cancellationToken = default)
    {
        var user = await _context.Users
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken)
            ?? throw new KeyNotFoundException("User not found.");

        var validationError = ValidatePinFormat(request.NewPin);
        if (validationError != null)
        {
            return (false, validationError);
        }

        // Find active OTP
        var activeOtps = await _context.OtpCodes
            .Where(o => o.UserId == user.Id
                && o.Purpose == OtpPurpose.PinReset
                && !o.IsUsed
                && o.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(o => o.CreatedAtUtc)
            .ToListAsync(cancellationToken);

        OtpCode? matchingOtp = null;
        foreach (var otp in activeOtps)
        {
            if (_otpService.VerifyOtp(request.Code.Trim(), otp.CodeHash))
            {
                matchingOtp = otp;
                break;
            }
        }

        if (matchingOtp == null)
        {
            return (false, "Invalid or expired verification code.");
        }

        matchingOtp.IsUsed = true;

        user.TransactionPinHash = _passwordHasher.HashPassword(request.NewPin.Trim());
        user.PinFailedAttempts = 0;
        user.PinLockoutEndUtc = null;

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("User {UserId} successfully reset their Transaction PIN via OTP.", userId);

        try
        {
            await _notificationService.EnqueueEmailAsync(
                user.Id,
                NotificationCategory.Security,
                user.Email,
                "Transaction PIN Reset Confirmed",
                $"<p>Dear {user.FirstName},</p><p>Your Ijevo Transaction PIN has been successfully reset.</p><p>If you did not perform this action, please contact support@ijevosend.com immediately.</p>",
                cancellationToken: cancellationToken
            );

            await _notificationService.EnqueueAsync(
                user.Id,
                NotificationChannel.InApp,
                NotificationCategory.Security,
                user.Id.ToString(),
                "Transaction PIN Reset",
                "Your 4-digit Transaction PIN was successfully reset.",
                metadataJson: System.Text.Json.JsonSerializer.Serialize(new { route = "/account/security" }),
                cancellationToken: cancellationToken
            );
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enqueue PIN reset confirmation for {Email}", user.Email);
        }

        return (true, "Transaction PIN reset successfully. You can now use your new PIN.");
    }

    private static string? ValidatePinFormat(string? pin)
    {
        if (string.IsNullOrWhiteSpace(pin))
        {
            return "PIN cannot be empty.";
        }

        var trimmed = pin.Trim();
        if (!Regex.IsMatch(trimmed, @"^[0-9]{4}$"))
        {
            return "Transaction PIN must be exactly 4 numeric digits.";
        }

        if (TrivialPins.Contains(trimmed))
        {
            return "PIN is too simple. Please avoid sequential or repeated numbers like 1234 or 1111.";
        }

        return null;
    }
}
