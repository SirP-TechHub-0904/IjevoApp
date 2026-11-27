using Ijevo.Application.Common;
using Ijevo.Application.Interfaces;
using Ijevo.Domain.Enums;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace Ijevo.Infrastructure.Data.Services;

public class EmailService : IEmailService
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SendOtpEmailAsync(
        string email,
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
            _ => "Your Ijevo Send verification code"
        };

        string actionTitle = purpose switch
        {
            OtpPurpose.EmailVerification => "Confirm Your Email Address",
            OtpPurpose.PasswordReset => "Reset Your Password",
            OtpPurpose.Login2FA => "Two-Factor Authentication",
            OtpPurpose.TransferApproval => "Authorize Payment Transfer",
            _ => "Verification Code"
        };

        string htmlBody = EmailTemplateBuilder.BuildOtpEmail(actionTitle, email, otpCode, purpose, 15);

        await SendEmailAsync(email, subject, htmlBody, true, cancellationToken);
    }

    public async Task SendEmailAsync(
        string toEmail,
        string subject,
        string body,
        bool isHtml = true,
        CancellationToken cancellationToken = default)
    {
        var smtpHost = _configuration["Smtp:Host"];
        var smtpPortStr = _configuration["Smtp:Port"];
        var smtpUser = _configuration["Smtp:User"];
        var smtpPass = _configuration["Smtp:Password"];
        var fromEmail = _configuration["Smtp:From"] ?? "noreply@ijevosend.com";

        if (string.IsNullOrWhiteSpace(smtpHost))
        {
            _logger.LogInformation("SMTP not configured. Email to {To} with Subject '{Subject}':\n{Body}", toEmail, subject, body);
            return;
        }

        try
        {
            int port = int.TryParse(smtpPortStr, out var p) ? p : 465;
            var secureOption = port == 465 
                ? SecureSocketOptions.SslOnConnect 
                : (port == 587 ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto);

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress("Ijevo Send", fromEmail));
            message.To.Add(MailboxAddress.Parse(toEmail));
            message.Subject = subject;

            var builder = new BodyBuilder();
            if (isHtml)
            {
                var finalHtml = body.Contains("<!DOCTYPE", StringComparison.OrdinalIgnoreCase)
                    ? body
                    : EmailTemplateBuilder.Wrap(subject, body);
                builder.HtmlBody = finalHtml;
            }
            else
            {
                builder.TextBody = body;
            }

            message.Body = builder.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(smtpHost, port, secureOption, cancellationToken);

            if (!string.IsNullOrWhiteSpace(smtpUser) && !string.IsNullOrWhiteSpace(smtpPass))
            {
                await client.AuthenticateAsync(smtpUser, smtpPass, cancellationToken);
            }

            await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            _logger.LogInformation("Email successfully dispatched via Mailcow to {To}", toEmail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send email via Mailcow SMTP to {To}", toEmail);
            _logger.LogWarning("Fallback: Email content for {To} (Subject: '{Subject}'):\n{Body}", toEmail, subject, body);
        }
    }
}
