using ControlFinanzas.Api.Application.Common;
using Microsoft.Extensions.Options;

namespace ControlFinanzas.Api.Application.Notifications;

public sealed class PushNotificationBackgroundService(
    IServiceScopeFactory scopeFactory,
    IClock clock,
    IOptions<NotificationOptions> options,
    ILogger<PushNotificationBackgroundService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.IsConfigured())
        {
            logger.LogInformation("Push notifications are not configured; scheduled reminders are disabled.");
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (clock.LocalNow.Hour >= options.Value.NormalizedHour)
                {
                    using var scope = scopeFactory.CreateScope();
                    var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
                    var result = await service.SendDueRemindersAsync(stoppingToken);
                    if (result.Sent > 0 || result.Failed > 0 || result.Expired > 0)
                    {
                        logger.LogInformation(
                            "Push reminder sweep: {Sent} sent, {Failed} failed, {Expired} expired.",
                            result.Sent,
                            result.Failed,
                            result.Expired);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Push reminder sweep failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
