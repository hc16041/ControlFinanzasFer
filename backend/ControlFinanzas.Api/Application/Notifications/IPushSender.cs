using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Application.Notifications;

public enum PushSendStatus
{
    Sent,
    Expired,
    Failed
}

public sealed record PushSendResult(PushSendStatus Status, int? StatusCode = null);

public interface IPushSender
{
    Task<PushSendResult> SendAsync(
        PushSubscription subscription,
        PushPayload payload,
        CancellationToken cancellationToken);
}
