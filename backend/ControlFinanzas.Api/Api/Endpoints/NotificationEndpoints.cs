using ControlFinanzas.Api.Application.Notifications;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/notifications").RequireAuthorization();
        group.MapGet("/config", (NotificationService service) => Results.Ok(service.GetConfig()));
        group.MapPost("/subscriptions", async (
            PushSubscriptionRequest request,
            HttpContext context,
            NotificationService service,
            CancellationToken cancellationToken) =>
        {
            var userAgent = context.Request.Headers.UserAgent.ToString();
            await service.SubscribeAsync(request, userAgent, cancellationToken);
            return Results.NoContent();
        });
        group.MapPost("/unsubscribe", async (
            PushUnsubscribeRequest request,
            NotificationService service,
            CancellationToken cancellationToken) =>
        {
            await service.UnsubscribeAsync(request, cancellationToken);
            return Results.NoContent();
        });
        group.MapPost("/test", async (NotificationService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.SendTestAsync(cancellationToken)));
    }
}
