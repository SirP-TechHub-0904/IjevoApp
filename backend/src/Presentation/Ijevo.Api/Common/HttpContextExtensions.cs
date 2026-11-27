namespace Ijevo.Api.Common;

public static class HttpContextExtensions
{
    /// <summary>
    /// Accurately extracts the real client IP address, handling Cloudflare, NGINX, and load balancers.
    /// </summary>
    public static string GetClientIpAddress(this HttpContext context)
    {
        // 1. Cloudflare proxy header
        if (context.Request.Headers.TryGetValue("CF-Connecting-IP", out var cfIp) && !string.IsNullOrWhiteSpace(cfIp))
        {
            return cfIp.ToString().Trim();
        }

        // 2. Standard X-Forwarded-For header (first IP is the original client)
        if (context.Request.Headers.TryGetValue("X-Forwarded-For", out var forwardedFor) && !string.IsNullOrWhiteSpace(forwardedFor))
        {
            var ips = forwardedFor.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (ips.Length > 0)
            {
                return ips[0];
            }
        }

        // 3. Fallback to direct TCP socket address
        return context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }

    /// <summary>
    /// Extracts device metadata (Browser, Mobile OS, Model) from User-Agent and custom mobile headers.
    /// </summary>
    public static string GetClientDeviceDescriptor(this HttpContext context)
    {
        var userAgent = context.Request.Headers.UserAgent.ToString();

        // Check for dedicated mobile app device headers if provided
        var deviceModel = context.Request.Headers["X-Device-Model"].ToString();
        var deviceOs = context.Request.Headers["X-Device-OS"].ToString();
        var appVersion = context.Request.Headers["X-App-Version"].ToString();

        if (!string.IsNullOrWhiteSpace(deviceModel) || !string.IsNullOrWhiteSpace(deviceOs))
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(appVersion)) parts.Add($"Ijevo/{appVersion}");
            if (!string.IsNullOrWhiteSpace(deviceModel)) parts.Add(deviceModel);
            if (!string.IsNullOrWhiteSpace(deviceOs)) parts.Add(deviceOs);

            return string.Join(" - ", parts);
        }

        return string.IsNullOrWhiteSpace(userAgent) ? "Unknown Device" : userAgent;
    }
}
