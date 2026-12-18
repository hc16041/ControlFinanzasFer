using WebPush;

namespace ControlFinanzas.Api.Infrastructure.Security;

public static class VapidKeyCommand
{
    public static void Run()
    {
        var keys = VapidHelper.GenerateVapidKeys();
        Console.WriteLine($"NOTIFICATIONS_VAPID_PUBLIC_KEY={keys.PublicKey}");
        Console.WriteLine($"NOTIFICATIONS_VAPID_PRIVATE_KEY={keys.PrivateKey}");
    }
}
