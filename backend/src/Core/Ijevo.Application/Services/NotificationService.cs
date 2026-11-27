using Ijevo.Application.Common;
using Ijevo.Application.DTOs.Notifications;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Ijevo.Application.Services;

public class NotificationService : INotificationService
{
    private readonly IApplicationDbContext _dbContext;
    private readonly ILogger<NotificationService> _logger;

    public NotificationService(IApplicationDbContext dbContext, ILogger<NotificationService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task EnqueueAsync(
        Guid? userId,
        NotificationChannel channel,
        NotificationCategory category,
        string target,
        string title,
        string body,
        string? metadataJson = null,
        CancellationToken cancellationToken = default)
    {
        // Cost & Anti-Spam Policy: SMS is strictly restricted to Security/OTP codes & phone verification
        if (channel == NotificationChannel.Sms && category != NotificationCategory.Security)
        {
            _logger.LogInformation("SMS dispatch suppressed for non-security category '{Category}' to {Target}. Policy: SMS is reserved exclusively for OTP & Phone Verification.", category, target);
            return;
        }

        var message = new NotificationMessage
        {
            UserId = userId,
            Channel = channel,
            Category = category,
            Target = target.Trim(),
            Title = title.Trim(),
            Body = body.Trim(),
            MetadataJson = metadataJson,
            Status = NotificationStatus.Queued,
            CreatedAtUtc = DateTime.UtcNow
        };

        _dbContext.NotificationMessages.Add(message);
        await _dbContext.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Enqueued {Channel} notification for {Target} (Category: {Category}): {Title}",
            channel, target, category, title);
    }

    public async Task EnqueueOtpAsync(
        Guid? userId,
        string email,
        string? phoneNumber,
        string otpCode,
        OtpPurpose purpose,
        CancellationToken cancellationToken = default)
    {
        string subject = purpose switch
        {
            OtpPurpose.EmailVerification => "Verify your Ijevo Send account",
            OtpPurpose.PasswordReset => "Reset your Ijevo Send password",
            OtpPurpose.Login2FA => "Your Ijevo Send security code",
            OtpPurpose.TransferApproval => "Approve your transfer on Ijevo Send",
            OtpPurpose.PinReset => "Reset your Transaction PIN - Ijevo Send",
            _ => "Your Ijevo Send verification code"
        };

        string actionTitle = purpose switch
        {
            OtpPurpose.EmailVerification => "Confirm Your Email Address",
            OtpPurpose.PasswordReset => "Reset Your Password",
            OtpPurpose.Login2FA => "Two-Factor Authentication",
            OtpPurpose.TransferApproval => "Authorize Payment Transfer",
            OtpPurpose.PinReset => "Reset Transaction PIN",
            _ => "Verification Code"
        };

        string htmlBody = EmailTemplateBuilder.BuildOtpEmail(actionTitle, email, otpCode, purpose, 15);

        // Enqueue Email to pool
        await EnqueueAsync(
            userId,
            NotificationChannel.Email,
            NotificationCategory.Security,
            email,
            subject,
            htmlBody,
            cancellationToken: cancellationToken);

        // If phone number is available, enqueue SMS (Strictly permitted for OTP & Phone Verification)
        if (!string.IsNullOrWhiteSpace(phoneNumber))
        {
            var smsBody = $"Your Ijevo verification code is {otpCode}. Valid for 15 minutes. Never share this code with anyone.";
            await EnqueueAsync(
                userId,
                NotificationChannel.Sms,
                NotificationCategory.Security,
                phoneNumber,
                "Verification Code",
                smsBody,
                cancellationToken: cancellationToken);
        }
    }

    public async Task EnqueueEmailAsync(
        Guid? userId,
        NotificationCategory category,
        string toEmail,
        string subject,
        string body,
        string? metadataJson = null,
        CancellationToken cancellationToken = default)
    {
        var htmlBody = body.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase)
            ? body
            : EmailTemplateBuilder.Wrap(subject, body);

        await EnqueueAsync(
            userId,
            NotificationChannel.Email,
            category,
            toEmail,
            subject,
            htmlBody,
            metadataJson,
            cancellationToken);
    }

    public async Task<List<NotificationDto>> GetUserNotificationsAsync(
        Guid userId,
        string? type = null,
        string? channel = null,
        bool unreadOnly = false,
        CancellationToken cancellationToken = default)
    {
        var query = _dbContext.NotificationMessages
            .Where(n => n.UserId == userId);

        if (!string.IsNullOrWhiteSpace(channel) && Enum.TryParse<NotificationChannel>(channel, true, out var ch))
        {
            query = query.Where(n => n.Channel == ch);
        }
        else
        {
            // Default to in-app or push notifications
            query = query.Where(n => n.Channel == NotificationChannel.InApp || n.Channel == NotificationChannel.Push);
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var normalizedType = type.ToLowerInvariant().Trim();
            if (Enum.TryParse<NotificationCategory>(normalizedType, true, out var cat))
            {
                query = query.Where(n => n.Category == cat);
            }
        }

        if (unreadOnly)
        {
            query = query.Where(n => !n.IsRead);
        }

        var list = await query
            .OrderByDescending(n => n.CreatedAtUtc)
            .Take(50)
            .ToListAsync(cancellationToken);

        return list.Select(n =>
        {
            string? route = null;
            if (!string.IsNullOrWhiteSpace(n.MetadataJson))
            {
                try
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(n.MetadataJson);
                    if (doc.RootElement.TryGetProperty("route", out var r))
                    {
                        route = r.GetString();
                    }
                }
                catch { }
            }

            return new NotificationDto(
                n.Id,
                n.Title,
                n.Body,
                n.CreatedAtUtc,
                n.IsRead,
                n.Category.ToString().ToLowerInvariant(),
                route,
                n.Channel.ToString(),
                n.MetadataJson
            );
        }).ToList();
    }

    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.NotificationMessages
            .CountAsync(n => n.UserId == userId && n.Channel == NotificationChannel.InApp && !n.IsRead, cancellationToken);
    }

    public async Task<bool> MarkAsReadAsync(Guid userId, Guid notificationId, CancellationToken cancellationToken = default)
    {
        var notif = await _dbContext.NotificationMessages
            .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId, cancellationToken);

        if (notif == null) return false;

        notif.IsRead = true;
        notif.ReadAtUtc = DateTime.UtcNow;
        await _dbContext.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<bool> MarkAllAsReadAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var unread = await _dbContext.NotificationMessages
            .Where(n => n.UserId == userId && n.Channel == NotificationChannel.InApp && !n.IsRead)
            .ToListAsync(cancellationToken);

        if (unread.Count == 0) return true;

        var now = DateTime.UtcNow;
        foreach (var n in unread)
        {
            n.IsRead = true;
            n.ReadAtUtc = now;
        }

        await _dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}
