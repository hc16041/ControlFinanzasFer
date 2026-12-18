namespace ControlFinanzas.Api.Domain.Entities;

public sealed class PushSubscription
{
    public Guid Id { get; set; }
    public string Endpoint { get; set; } = string.Empty;
    public string P256dh { get; set; } = string.Empty;
    public string Auth { get; set; } = string.Empty;
    public string? UserAgent { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }

    public List<NotificationDelivery> Deliveries { get; set; } = [];
}

public sealed class NotificationDelivery
{
    public Guid Id { get; set; }
    public Guid SubscriptionId { get; set; }
    public string ReminderKey { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public DateTimeOffset SentAtUtc { get; set; }

    public PushSubscription Subscription { get; set; } = null!;
}
