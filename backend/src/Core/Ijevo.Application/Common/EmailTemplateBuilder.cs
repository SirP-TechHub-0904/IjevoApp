using System;
using System.IO;
using System.Reflection;
using Ijevo.Domain.Enums;

namespace Ijevo.Application.Common;

public static class EmailTemplateBuilder
{
    private static string? _templateCache;

    private static string LoadTemplate()
    {
        if (_templateCache != null) return _templateCache;

        // 1. Try physical file on disk
        var diskPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Templates", "Email", "email_template.html");
        if (File.Exists(diskPath))
        {
            _templateCache = File.ReadAllText(diskPath);
            return _templateCache;
        }

        // 2. Try Embedded Resource
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = "Ijevo.Application.Templates.Email.email_template.html";
        using var stream = assembly.GetManifestResourceStream(resourceName);
        if (stream != null)
        {
            using var reader = new StreamReader(stream);
            _templateCache = reader.ReadToEnd();
            return _templateCache;
        }

        throw new FileNotFoundException("Email template 'email_template.html' could not be located.");
    }

    public static string BuildOtpEmail(
        string title,
        string recipientEmail,
        string otpCode,
        OtpPurpose purpose,
        int expirationMinutes = 15)
    {
        var bodyMessage = $"Please use the following 6-digit one-time code to complete your request. This code will expire in <strong>{expirationMinutes} minutes</strong>.";

        var highlightBox = $@"
                    <tr>
                        <td align=""center"">
                            <div class=""otp-box"" style=""border-radius: 14px; padding: 22px 16px; text-align: center; margin: 10px 0; border: 2px dashed #0284C7; background-color: #F0F9FF;"">
                                <span class=""otp-digits"" style=""font-size: 36px; font-weight: 700; letter-spacing: 12px; padding-left: 12px; font-family: -apple-system, BlinkMacSystemFont, 'SF Pro Display', 'Segoe UI', Roboto, monospace; line-height: 1.2; color: #0284C7; display: inline-block;"">{otpCode}</span>
                            </div>
                        </td>
                    </tr>";

        return Render(
            title: title,
            bodyMessage: bodyMessage,
            highlightBoxHtml: highlightBox,
            preheader: $"Your verification code is {otpCode}. Valid for {expirationMinutes} minutes.");
    }

    public static string Wrap(
        string title,
        string bodyMessage,
        string? preheader = null)
    {
        return Render(
            title: title,
            bodyMessage: bodyMessage,
            highlightBoxHtml: "",
            preheader: preheader ?? title);
    }

    private static string Render(
        string title,
        string bodyMessage,
        string highlightBoxHtml,
        string preheader,
        string supportEmail = "support@ijevosend.com")
    {
        var template = LoadTemplate();

        return template
            .Replace("{{TITLE}}", title)
            .Replace("{{PREHEADER}}", preheader)
            .Replace("{{BODY_MESSAGE}}", bodyMessage)
            .Replace("{{HIGHLIGHT_BOX}}", highlightBoxHtml)
            .Replace("{{SUPPORT_EMAIL}}", supportEmail)
            .Replace("{{YEAR}}", DateTime.UtcNow.Year.ToString());
    }

    public static void ClearCache()
    {
        _templateCache = null;
    }
}
