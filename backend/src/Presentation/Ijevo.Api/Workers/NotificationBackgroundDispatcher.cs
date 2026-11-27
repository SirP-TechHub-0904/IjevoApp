using Ijevo.Application.Interfaces;
using Ijevo.Domain.Entities;
using Ijevo.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Ijevo.Api.Workers;

public class NotificationBackgroundDispatcher : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationBackgroundDispatcher> _logger;

    public NotificationBackgroundDispatcher(
        IServiceProvider serviceProvider,
        IConfiguration configuration,
        ILogger<NotificationBackgroundDispatcher> logger)
    {
        _serviceProvider = serviceProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Notification Outbox Dispatcher Worker started.");

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));

        while (!stoppingToken.IsCancellationRequested && await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await ProcessQueuedNotificationsAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled error during notification outbox dispatch loop.");
            }
        }

        _logger.LogInformation("Notification Outbox Dispatcher Worker stopping.");
    }

    private async Task ProcessQueuedNotificationsAsync(CancellationToken cancellationToken)
    {
        using var scope = _serviceProvider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<IApplicationDbContext>();
        var emailService = scope.ServiceProvider.GetRequiredService<IEmailService>();

        List<NotificationMessage> pendingMessages;
        try
        {
            pendingMessages = await dbContext.NotificationMessages
                .Where(n => n.Status == NotificationStatus.Queued && n.RetryCount < 3)
                .OrderBy(n => n.CreatedAtUtc)
                .Take(20)
                .ToListAsync(cancellationToken);
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208)
        {
            // Table NotificationMessages does not exist yet before migration is applied
            _logger.LogWarning("NotificationMessages table does not exist in database yet. Waiting for database migration to be applied.");
            return;
        }

        if (pendingMessages.Count == 0) return;

        _logger.LogInformation("Dispatching {Count} queued notifications...", pendingMessages.Count);

        foreach (var message in pendingMessages)
        {
            try
            {
                message.Status = NotificationStatus.Processing;

                switch (message.Channel)
                {
                    case NotificationChannel.Email:
                        await emailService.SendEmailAsync(message.Target, message.Title, message.Body, true, cancellationToken);
                        break;

                    case NotificationChannel.InApp:
                        // In-app notifications are persisted in DB and read by mobile / web apps
                        break;

                    case NotificationChannel.Push:
                        await SendOneSignalPushAsync(message, cancellationToken);
                        break;

                    case NotificationChannel.Sms:
                    case NotificationChannel.WhatsApp:
                        // Ready for external gateways (Twilio, Termii)
                        _logger.LogInformation("Processed {Channel} dispatch to {Target}: {Title}", message.Channel, message.Target, message.Title);
                        break;
                }

                message.Status = NotificationStatus.Sent;
                message.SentAtUtc = DateTime.UtcNow;
                message.LastError = null;
            }
            catch (Exception ex)
            {
                message.RetryCount++;
                message.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                message.Status = message.RetryCount >= 3 ? NotificationStatus.Failed : NotificationStatus.Queued;

                _logger.LogWarning(ex, "Failed to deliver notification {Id} (Attempt {Attempt}/3)", message.Id, message.RetryCount);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task SendOneSignalPushAsync(NotificationMessage message, CancellationToken cancellationToken)
    {
        var appId = _configuration["OneSignal:AppId"] ?? _configuration["OneSignal__AppId"];
        var apiKey = _configuration["OneSignal:RestApiKey"] ?? _configuration["OneSignal__RestApiKey"];

        if (string.IsNullOrWhiteSpace(appId) || string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("OneSignal credentials not configured. Skipping push delivery for {Id}", message.Id);
            return;
        }

        try
        {
            using var httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Add("Authorization", $"Key {apiKey}");

            object payload;
            if (message.UserId.HasValue)
            {
                payload = new
                {
                    app_id = appId,
                    headings = new { en = message.Title },
                    contents = new { en = message.Body },
                    include_aliases = new { external_id = new[] { message.UserId.Value.ToString() } },
                    target_channel = "push"
                };
            }
            else if (!string.IsNullOrWhiteSpace(message.Target) && Guid.TryParse(message.Target, out _))
            {
                payload = new
                {
                    app_id = appId,
                    headings = new { en = message.Title },
                    contents = new { en = message.Body },
                    include_aliases = new { external_id = new[] { message.Target } },
                    target_channel = "push"
                };
            }
            else
            {
                payload = new
                {
                    app_id = appId,
                    headings = new { en = message.Title },
                    contents = new { en = message.Body },
                    included_segments = new[] { "Total Subscriptions" }
                };
            }

            var json = System.Text.Json.JsonSerializer.Serialize(payload);
            using var content = new StringContent(json, System.Text.Encoding.UTF8, "application/json");

            var response = await httpClient.PostAsync("https://onesignal.com/api/v1/notifications", content, cancellationToken);
            var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
            {
                _logger.LogInformation("OneSignal push notification dispatched for message {Id}: {Response}", message.Id, responseBody);
            }
            else
            {
                _logger.LogWarning("OneSignal push dispatch failed for message {Id} ({StatusCode}): {Response}", message.Id, response.StatusCode, responseBody);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Exception while sending OneSignal push notification for message {Id}", message.Id);
        }
    }
}
