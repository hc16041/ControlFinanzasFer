using WebPush;

namespace ControlFinanzas.Api.Application.Notifications;

public sealed class NotificationOptions
{
    public string? VapidPublicKey { get; set; }
    public string? VapidPrivateKey { get; set; }
    public string? Subject { get; set; }
    public int Hour { get; set; } = 9;

    public int NormalizedHour => Math.Clamp(Hour, 0, 23);

    public bool IsConfigured()
    {
        if (string.IsNullOrWhiteSpace(VapidPublicKey)
            || string.IsNullOrWhiteSpace(VapidPrivateKey)
            || string.IsNullOrWhiteSpace(Subject))
        {
            return false;
        }

        try
        {
            VapidHelper.ValidateSubject(Subject.Trim());
            VapidHelper.ValidatePublicKey(VapidPublicKey.Trim());
            VapidHelper.ValidatePrivateKey(VapidPrivateKey.Trim());
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public string PublicKey => VapidPublicKey!.Trim();
    public string PrivateKey => VapidPrivateKey!.Trim();
    public string VapidSubject => Subject!.Trim();
}

public sealed record NotificationConfigDto(bool Enabled, string? PublicKey, int Hour);

public sealed record PushSubscriptionKeys(string? P256dh, string? Auth);

public sealed record PushSubscriptionRequest(string? Endpoint, PushSubscriptionKeys? Keys);

public sealed record PushUnsubscribeRequest(string? Endpoint);

public sealed record PushTestResultDto(int Sent, int Expired, int Failed);

public sealed record PushPayload(string Title, string Body, string Url, string Tag);

public sealed record ReminderItem(string Key, string Kind, Guid ItemId, string Name, DateOnly DueDate, string Url);

public sealed record ReminderSweepResult(int Sent, int Failed, int Expired, int Skipped);
