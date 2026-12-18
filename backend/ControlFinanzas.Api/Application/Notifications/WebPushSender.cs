using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using WebPush;
using PushSubscriptionEntity = ControlFinanzas.Api.Domain.Entities.PushSubscription;
using WebPushSubscription = WebPush.PushSubscription;

namespace ControlFinanzas.Api.Application.Notifications;

public sealed class WebPushSender(
    IOptions<NotificationOptions> options,
    ILogger<WebPushSender> logger) : IPushSender, IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly WebPushClient client = new();
    private readonly NotificationOptions options = options.Value;

    public async Task<PushSendResult> SendAsync(
        PushSubscriptionEntity subscription,
        PushPayload payload,
        CancellationToken cancellationToken)
    {
        try
        {
            var webSubscription = new WebPushSubscription(subscription.Endpoint, subscription.P256dh, subscription.Auth);
            var vapidDetails = new VapidDetails(options.VapidSubject, options.PublicKey, options.PrivateKey);
            var sendOptions = new Dictionary<string, object>
            {
                ["vapidDetails"] = vapidDetails,
                ["TTL"] = 86_400,
                ["headers"] = new Dictionary<string, object>
                {
                    ["Urgency"] = "high"
                }
            };

            await client.SendNotificationAsync(
                webSubscription,
                JsonSerializer.Serialize(payload, JsonOptions),
                sendOptions,
                cancellationToken);
            return new PushSendResult(PushSendStatus.Sent);
        }
        catch (WebPushException exception)
        {
            var statusCode = (int)exception.StatusCode;
            if (exception.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return new PushSendResult(PushSendStatus.Expired, statusCode);
            }

            logger.LogWarning(
                "Push delivery failed for subscription {SubscriptionId} with HTTP {StatusCode}.",
                subscription.Id,
                statusCode);
            return new PushSendResult(PushSendStatus.Failed, statusCode);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Push delivery failed for subscription {SubscriptionId}.", subscription.Id);
            return new PushSendResult(PushSendStatus.Failed);
        }
    }

    public void Dispose() => client.Dispose();
}
