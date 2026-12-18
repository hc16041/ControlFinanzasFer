using System.Net;
using System.Net.Http.Json;
using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Calendar;
using ControlFinanzas.Api.Application.Categories;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Debts;
using ControlFinanzas.Api.Application.Notifications;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using WebPush;

namespace ControlFinanzas.Api.Tests;

public sealed class NotificationTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);
    private static readonly Lazy<VapidDetails> LazyVapid = new(() => WebPush.VapidHelper.GenerateVapidKeys());

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakePushSender : IPushSender
    {
        public List<(Guid SubscriptionId, PushPayload Payload)> Sent { get; } = [];

        public Queue<PushSendStatus> Statuses { get; } = new();

        public Task<PushSendResult> SendAsync(
            ControlFinanzas.Api.Domain.Entities.PushSubscription subscription,
            PushPayload payload,
            CancellationToken cancellationToken)
        {
            Sent.Add((subscription.Id, payload));
            var status = Statuses.Count > 0 ? Statuses.Dequeue() : PushSendStatus.Sent;
            return Task.FromResult(new PushSendResult(
                status,
                status switch
                {
                    PushSendStatus.Expired => 410,
                    PushSendStatus.Failed => 500,
                    _ => null
                }));
        }
    }

    private static TestAppFactory NewFactory(
        FakePushSender? sender = null,
        bool notificationsEnabled = true)
    {
        var settings = new Dictionary<string, string?>();
        if (notificationsEnabled)
        {
            var vapid = LazyVapid.Value;
            settings["Notifications:VapidPublicKey"] = vapid.PublicKey;
            settings["Notifications:VapidPrivateKey"] = vapid.PrivateKey;
            settings["Notifications:Subject"] = "mailto:owner@example.test";
            settings["Notifications:Hour"] = "9";
        }

        return new TestAppFactory(
            extraSettings: settings,
            timeProvider: new FixedTimeProvider(FixedUtc),
            configureServices: services =>
            {
                if (sender is not null)
                {
                    services.RemoveAll<IPushSender>();
                    services.AddSingleton<IPushSender>(sender);
                }
            });
    }

    private static async Task<T> ReadOkAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Expected success but got {(int)response.StatusCode}: {body}");
        return System.Text.Json.JsonSerializer.Deserialize<T>(body, TestAppFactory.JsonOptions)!;
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {(int)status} but got {(int)response.StatusCode}: {body}");
        using var document = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal(code, document.RootElement.GetProperty("code").GetString());
    }

    private static async Task<AccountDto> CreateAccountAsync(
        HttpClient client,
        string name,
        string type,
        decimal? initialAmount = null,
        int? cutoffDay = null,
        int? dueDay = null)
    {
        var response = await client.PostAsJsonAsync("/api/accounts", new
        {
            name,
            type,
            initialAmount,
            creditLimit = type == "card" ? 500m : (decimal?)null,
            cutoffDay,
            dueDay
        });
        return await ReadOkAsync<AccountDto>(response);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name)
    {
        return await ReadOkAsync<CategoryDto>(await client.PostAsJsonAsync("/api/categories", new
        {
            name,
            kind = "expense"
        }));
    }

    private static async Task<DebtDto> CreateDebtAsync(
        HttpClient client,
        string name,
        string kind,
        decimal balance,
        decimal monthlyPayment,
        int dueDay,
        string balanceDate = "2026-12-01")
    {
        return await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name,
            kind,
            annualRate = (decimal?)null,
            balance,
            balanceDate,
            monthlyPayment,
            dueDay
        }));
    }

    [Fact]
    public async Task Config_requires_authentication_and_hides_public_key_when_disabled()
    {
        using var factory = NewFactory(notificationsEnabled: false);
        using var anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/notifications/config")).StatusCode);

        using var client = await factory.CreateAuthenticatedClientAsync();
        var config = await ReadOkAsync<NotificationConfigDto>(await client.GetAsync("/api/notifications/config"));
        Assert.False(config.Enabled);
        Assert.Null(config.PublicKey);
        Assert.Equal(9, config.Hour);

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/notifications/subscriptions", new
            {
                endpoint = "https://push.example.test/sub",
                keys = new { p256dh = "p256dh", auth = "auth" }
            }),
            HttpStatusCode.ServiceUnavailable,
            "NOTIFICATIONS_NOT_CONFIGURED");
    }

    [Fact]
    public async Task Subscription_endpoints_upsert_validate_unsubscribe_and_send_test()
    {
        var sender = new FakePushSender();
        using var factory = NewFactory(sender);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var config = await ReadOkAsync<NotificationConfigDto>(await client.GetAsync("/api/notifications/config"));
        Assert.True(config.Enabled);
        Assert.Equal(LazyVapid.Value.PublicKey, config.PublicKey);
        Assert.Equal(9, config.Hour);

        const string endpoint = "https://push.example.test/sub/1";
        var subscribe = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint,
            keys = new { p256dh = "first-key", auth = "first-auth" }
        });
        Assert.Equal(HttpStatusCode.NoContent, subscribe.StatusCode);

        var resubscribe = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint,
            keys = new { p256dh = "second-key", auth = "second-auth" }
        });
        Assert.Equal(HttpStatusCode.NoContent, resubscribe.StatusCode);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var stored = await db.PushSubscriptions.AsNoTracking().SingleAsync();
            Assert.Equal(endpoint, stored.Endpoint);
            Assert.Equal("second-key", stored.P256dh);
            Assert.Equal("second-auth", stored.Auth);
        }

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/notifications/subscriptions", new
            {
                endpoint = "http://insecure.example.test/sub",
                keys = new { p256dh = "p256dh", auth = "auth" }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SUBSCRIPTION");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/notifications/subscriptions", new
            {
                endpoint = "https://push.example.test/sub/2",
                keys = new { p256dh = "", auth = "auth" }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SUBSCRIPTION");

        var testResult = await ReadOkAsync<PushTestResultDto>(
            await client.PostAsync("/api/notifications/test", null));
        Assert.Equal(1, testResult.Sent);
        Assert.Equal(0, testResult.Failed);
        Assert.Equal(0, testResult.Expired);
        var sentTest = Assert.Single(sender.Sent);
        Assert.Equal("Notificaciones activadas", sentTest.Payload.Title);

        var unsubscribe = await client.PostAsJsonAsync("/api/notifications/unsubscribe", new { endpoint });
        Assert.Equal(HttpStatusCode.NoContent, unsubscribe.StatusCode);
        var unsubscribeAgain = await client.PostAsJsonAsync("/api/notifications/unsubscribe", new { endpoint });
        Assert.Equal(HttpStatusCode.NoContent, unsubscribeAgain.StatusCode);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(0, await db.PushSubscriptions.CountAsync());
        }
    }

    [Fact]
    public async Task Reminders_notify_one_day_before_cards_debts_and_unlinked_rules_and_deduplicate()
    {
        var sender = new FakePushSender();
        using var factory = NewFactory(sender);
        using var client = await factory.CreateAuthenticatedClientAsync();

        await CreateAccountAsync(client, "BAC", "card", initialAmount: 100m, cutoffDay: 9, dueDay: 16);
        await CreateAccountAsync(client, "Sin deuda", "card", initialAmount: 0m, cutoffDay: 9, dueDay: 16);
        await CreateAccountAsync(client, "Otra fecha", "card", initialAmount: 50m, cutoffDay: 9, dueDay: 17);

        await CreateDebtAsync(client, "Préstamo personal", "normal", 500m, 100m, 16);
        await CreateDebtAsync(client, "Deuda mañana", "extrafinanciamiento", 200m, 50m, 16);
        await CreateDebtAsync(client, "Deuda otro día", "normal", 300m, 50m, 17);
        await CreateDebtAsync(client, "Deuda sin pago", "normal", 300m, 0m, 16);
        await CreateDebtAsync(client, "Tarjeta en deudas", "card", 300m, 0m, 16);

        var debtCategory = await CreateCategoryAsync(client, "Deudas");
        await ReadOkAsync<RecurringRuleDto>(await client.PostAsJsonAsync("/api/recurring-rules", new
        {
            name = "Cuota antigua",
            kind = "debt",
            amount = 40m,
            categoryId = debtCategory.Id,
            days = new[] { 16 }
        }));

        var linkedDebt = await CreateDebtAsync(client, "Préstamo con regla", "normal", 400m, 70m, 17);
        await ReadOkAsync<RecurringRuleDto>(await client.PostAsJsonAsync("/api/recurring-rules", new
        {
            name = "Regla vinculada",
            kind = "debt",
            amount = 70m,
            categoryId = debtCategory.Id,
            days = new[] { 16 },
            debtId = linkedDebt.Id
        }));

        const string endpoint = "https://push.example.test/sub/reminders";
        var subscribe = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint,
            keys = new { p256dh = "p256dh-key", auth = "auth-key" }
        });
        Assert.Equal(HttpStatusCode.NoContent, subscribe.StatusCode);

        ReminderSweepResult first;
        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
            var due = await service.GetDueRemindersAsync(new DateOnly(2026, 12, 15), CancellationToken.None);
            Assert.Equal(5, due.Count);
            Assert.Contains(due, item => item.Name == "BAC" && item.Kind == "card");
            Assert.Contains(due, item => item.Name == "Préstamo personal" && item.Kind == "debt");
            Assert.Contains(due, item => item.Name == "Deuda mañana" && item.Kind == "debt");
            Assert.Contains(due, item => item.Name == "Préstamo con regla" && item.Kind == "debt");
            Assert.Contains(due, item => item.Name == "Cuota antigua" && item.Url == "/calendario");
            Assert.DoesNotContain(due, item => item.Name is "Sin deuda" or "Otra fecha" or "Deuda otro día"
                or "Deuda sin pago" or "Tarjeta en deudas" or "Regla vinculada");
            first = await service.SendDueRemindersAsync(CancellationToken.None);
        }

        Assert.Equal(1, first.Sent);
        Assert.Equal(0, first.Failed);
        Assert.Equal(0, first.Expired);
        var sent = Assert.Single(sender.Sent);
        Assert.Equal("Vencimientos de pago mañana", sent.Payload.Title);
        Assert.Contains("Tarjetas: BAC", sent.Payload.Body);
        Assert.Contains("Deuda mañana", sent.Payload.Body);
        Assert.Contains("Préstamo con regla", sent.Payload.Body);
        Assert.Contains("Préstamo personal", sent.Payload.Body);
        Assert.Contains("y 1 más", sent.Payload.Body);
        Assert.DoesNotContain("Sin deuda", sent.Payload.Body);
        Assert.DoesNotContain("Otra fecha", sent.Payload.Body);
        Assert.DoesNotContain("Deuda otro día", sent.Payload.Body);
        Assert.DoesNotContain("Deuda sin pago", sent.Payload.Body);
        Assert.DoesNotContain("Tarjeta en deudas", sent.Payload.Body);
        Assert.DoesNotContain("Regla vinculada", sent.Payload.Body);
        Assert.Equal("/calendario", sent.Payload.Url);
        Assert.Equal("cf-due-20261216", sent.Payload.Tag);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var deliveries = await db.NotificationDeliveries.AsNoTracking().ToListAsync();
            Assert.Equal(5, deliveries.Count);
            Assert.All(deliveries, item => Assert.Equal(new DateOnly(2026, 12, 16), item.DueDate));
        }

        ReminderSweepResult second;
        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
            second = await service.SendDueRemindersAsync(CancellationToken.None);
        }

        Assert.Equal(0, second.Sent);
        Assert.Equal(1, second.Skipped);
        Assert.Single(sender.Sent);
    }

    [Fact]
    public async Task Expired_subscription_is_removed_during_sweep()
    {
        var sender = new FakePushSender();
        sender.Statuses.Enqueue(PushSendStatus.Expired);
        using var factory = NewFactory(sender);
        using var client = await factory.CreateAuthenticatedClientAsync();
        await CreateAccountAsync(client, "BAC", "card", initialAmount: 100m, cutoffDay: 9, dueDay: 16);

        var subscribe = await client.PostAsJsonAsync("/api/notifications/subscriptions", new
        {
            endpoint = "https://push.example.test/sub/expired",
            keys = new { p256dh = "p256dh-key", auth = "auth-key" }
        });
        Assert.Equal(HttpStatusCode.NoContent, subscribe.StatusCode);

        ReminderSweepResult result;
        using (var scope = factory.Services.CreateScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<NotificationService>();
            result = await service.SendDueRemindersAsync(CancellationToken.None);
        }

        Assert.Equal(0, result.Sent);
        Assert.Equal(1, result.Expired);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(0, await db.PushSubscriptions.CountAsync());
        }
    }

    [Fact]
    public void Next_occurrence_clamps_month_end_for_due_day_31()
    {
        Assert.Equal(new DateOnly(2026, 2, 28), DueDateCalculator.NextOccurrence(31, new DateOnly(2026, 2, 27)));
        Assert.Equal(new DateOnly(2026, 2, 28), DueDateCalculator.NextOccurrence(31, new DateOnly(2026, 2, 28)));
        Assert.Equal(new DateOnly(2026, 3, 31), DueDateCalculator.NextOccurrence(31, new DateOnly(2026, 3, 1)));
        Assert.Equal(new DateOnly(2026, 12, 16), DueDateCalculator.NextOccurrence(16, new DateOnly(2026, 12, 15)));
    }
}
