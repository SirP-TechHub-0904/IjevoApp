using Ijevo.Domain.Enums;

namespace Ijevo.Application.Interfaces;

public interface IEmailService
{
    Task SendOtpEmailAsync(string email, string otpCode, OtpPurpose purpose, CancellationToken cancellationToken = default);
    Task SendEmailAsync(string toEmail, string subject, string body, bool isHtml = true, CancellationToken cancellationToken = default);
}
