using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Calendar;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Debts;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ControlFinanzas.Api.Application.Notifications;

public sealed class NotificationService(
    AppDbContext db,
    IClock clock,
    AccountService accounts,
    DebtService debts,
    IPushSender sender,
    IOptions<NotificationOptions> options,
    ILogger<NotificationService> logger)
{
    private readonly NotificationOptions options = options.Value;

    public NotificationConfigDto GetConfig()
    {
        var configured = options.IsConfigured();
        return new NotificationConfigDto(configured, configured ? options.PublicKey : null, options.NormalizedHour);
    }

    public async Task SubscribeAsync(
        PushSubscriptionRequest request,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var (endpoint, p256dh, auth) = ValidateSubscription(request);
        var normalizedUserAgent = userAgent?.Trim();
        if (string.IsNullOrEmpty(normalizedUserAgent))
        {
            normalizedUserAgent = null;
        }
        else if (normalizedUserAgent.Length > 512)
        {
            normalizedUserAgent = normalizedUserAgent[..512];
        }

        var now = clock.UtcNow;
        var existing = await db.PushSubscriptions
            .FirstOrDefaultAsync(item => item.Endpoint == endpoint, cancellationToken);
        if (existing is null)
        {
            db.PushSubscriptions.Add(new PushSubscription
            {
                Id = Guid.NewGuid(),
                Endpoint = endpoint,
                P256dh = p256dh,
                Auth = auth,
                UserAgent = normalizedUserAgent,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            });
        }
        else
        {
            existing.P256dh = p256dh;
            existing.Auth = auth;
            existing.UserAgent = normalizedUserAgent;
            existing.UpdatedAtUtc = now;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task UnsubscribeAsync(PushUnsubscribeRequest request, CancellationToken cancellationToken)
    {
        var endpoint = request.Endpoint?.Trim();
        if (string.IsNullOrWhiteSpace(endpoint) || endpoint.Length > 2048)
        {
            throw AppException.BadRequest("INVALID_SUBSCRIPTION", "La suscripción push no es válida.");
        }

        await db.PushSubscriptions
            .Where(item => item.Endpoint == endpoint)
            .ExecuteDeleteAsync(cancellationToken);
    }

    public async Task<PushTestResultDto> SendTestAsync(CancellationToken cancellationToken)
    {
        EnsureConfigured();
        var subscriptions = await db.PushSubscriptions.AsNoTracking().ToListAsync(cancellationToken);
        if (subscriptions.Count == 0)
        {
            return new PushTestResultDto(0, 0, 0);
        }

        var payload = new PushPayload(
            "Notificaciones activadas",
            "Vas a recibir un aviso un día antes de tus vencimientos de tarjetas y deudas.",
            "/configuracion",
            "cf-test");
        var sent = 0;
        var expired = 0;
        var failed = 0;
        foreach (var subscription in subscriptions)
        {
            var result = await sender.SendAsync(subscription, payload, cancellationToken);
            switch (result.Status)
            {
                case PushSendStatus.Sent:
                    sent += 1;
                    break;
                case PushSendStatus.Expired:
                    expired += 1;
                    await RemoveSubscriptionAsync(subscription.Id, cancellationToken);
                    break;
                default:
                    failed += 1;
                    break;
            }
        }

        return new PushTestResultDto(sent, expired, failed);
    }

    public async Task<ReminderSweepResult> SendDueRemindersAsync(CancellationToken cancellationToken)
    {
        if (!options.IsConfigured())
        {
            return new ReminderSweepResult(0, 0, 0, 0);
        }

        var subscriptions = await db.PushSubscriptions.AsNoTracking().ToListAsync(cancellationToken);
        if (subscriptions.Count == 0)
        {
            return new ReminderSweepResult(0, 0, 0, 0);
        }

        var reminders = await GetDueRemindersAsync(clock.Today, cancellationToken);
        if (reminders.Count == 0)
        {
            return new ReminderSweepResult(0, 0, 0, 0);
        }

        var keys = reminders.Select(item => item.Key).ToList();
        var sent = 0;
        var failed = 0;
        var expired = 0;
        var skipped = 0;
        foreach (var subscription in subscriptions)
        {
            var deliveredKeys = await db.NotificationDeliveries.AsNoTracking()
                .Where(item => item.SubscriptionId == subscription.Id && keys.Contains(item.ReminderKey))
                .Select(item => item.ReminderKey)
                .ToListAsync(cancellationToken);
            var delivered = deliveredKeys.ToHashSet(StringComparer.Ordinal);
            var pending = reminders.Where(item => !delivered.Contains(item.Key)).ToList();
            if (pending.Count == 0)
            {
                skipped += 1;
                continue;
            }

            var payload = BuildPayload(pending);
            var result = await sender.SendAsync(subscription, payload, cancellationToken);
            switch (result.Status)
            {
                case PushSendStatus.Sent:
                    sent += 1;
                    foreach (var item in pending)
                    {
                        db.NotificationDeliveries.Add(new NotificationDelivery
                        {
                            Id = Guid.NewGuid(),
                            SubscriptionId = subscription.Id,
                            ReminderKey = item.Key,
                            DueDate = item.DueDate,
                            SentAtUtc = clock.UtcNow
                        });
                    }

                    await db.SaveChangesAsync(cancellationToken);
                    break;
                case PushSendStatus.Expired:
                    expired += 1;
                    await RemoveSubscriptionAsync(subscription.Id, cancellationToken);
                    break;
                default:
                    failed += 1;
                    logger.LogWarning(
                        "Reminder push failed for subscription {SubscriptionId} with status {StatusCode}.",
                        subscription.Id,
                        result.StatusCode);
                    break;
            }
        }

        return new ReminderSweepResult(sent, failed, expired, skipped);
    }

    public async Task<IReadOnlyList<ReminderItem>> GetDueRemindersAsync(
        DateOnly today,
        CancellationToken cancellationToken)
    {
        var tomorrow = today.AddDays(1);
        var result = new List<ReminderItem>();

        var accountList = await accounts.ListAsync(false, cancellationToken);
        foreach (var card in accountList.Where(account =>
                     account.Type == "card" &&
                     (account.Debt ?? 0m) > 0m &&
                     account.DueDay is not null))
        {
            if (DueDateCalculator.NextOccurrence(card.DueDay!.Value, today) == tomorrow)
            {
                result.Add(new ReminderItem(
                    $"card:{card.Id:N}:{tomorrow:yyyy-MM-dd}",
                    "card",
                    card.Id,
                    card.Name,
                    tomorrow,
                    "/tarjetas"));
            }
        }

        var activeDebtRules = await db.RecurringRules.AsNoTracking()
            .Where(rule => !rule.IsArchived && rule.Kind == RecurringRuleKind.Debt)
            .ToListAsync(cancellationToken);
        var linkedRulesByDebt = activeDebtRules
            .Where(rule => rule.DebtId is not null)
            .GroupBy(rule => rule.DebtId!.Value)
            .ToDictionary(group => group.Key, group => group.ToList());
        var debtList = await debts.ListAsync(false, cancellationToken);
        var knownDebtNames = debtList
            .Where(debt => debt.Kind != "card")
            .Select(debt => debt.Name.Trim())
            .Where(name => name.Length > 0)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var debt in debtList.Where(debt => debt.Kind != "card" && debt.TotalBalance > 0m))
        {
            var dueTomorrow = false;
            if (linkedRulesByDebt.TryGetValue(debt.Id, out var linkedRules) && linkedRules.Count > 0)
            {
                dueTomorrow = linkedRules.Any(rule =>
                    RuleSchedule.ForMonth(rule, tomorrow.Year, tomorrow.Month)
                        .Any(occurrence => occurrence.Date == tomorrow));
            }
            else if (debt.MonthlyPayment > 0m)
            {
                dueTomorrow = DueDateCalculator.NextOccurrence(debt.DueDay, today) == tomorrow;
            }

            if (!dueTomorrow)
            {
                continue;
            }

            result.Add(new ReminderItem(
                $"debt:{debt.Id:N}:{tomorrow:yyyy-MM-dd}",
                "debt",
                debt.Id,
                debt.Name,
                tomorrow,
                "/deudas"));
        }

        foreach (var rule in activeDebtRules.Where(rule => rule.DebtId is null))
        {
            var name = rule.Name.Trim();
            if (name.Length == 0 || knownDebtNames.Contains(name))
            {
                continue;
            }

            var dueTomorrow = RuleSchedule.ForMonth(rule, tomorrow.Year, tomorrow.Month)
                .Any(occurrence => occurrence.Date == tomorrow);
            if (!dueTomorrow)
            {
                continue;
            }

            result.Add(new ReminderItem(
                $"rule:{rule.Id:N}:{tomorrow:yyyy-MM-dd}",
                "debt",
                rule.Id,
                rule.Name,
                tomorrow,
                "/calendario"));
        }

        return result;
    }

    private async Task RemoveSubscriptionAsync(Guid subscriptionId, CancellationToken cancellationToken)
    {
        var tracked = await db.PushSubscriptions.FindAsync([subscriptionId], cancellationToken);
        if (tracked is not null)
        {
            db.PushSubscriptions.Remove(tracked);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private void EnsureConfigured()
    {
        if (!options.IsConfigured())
        {
            throw new AppException(
                "NOTIFICATIONS_NOT_CONFIGURED",
                "Las notificaciones no están configuradas.",
                503);
        }
    }

    private static (string Endpoint, string P256dh, string Auth) ValidateSubscription(PushSubscriptionRequest request)
    {
        var endpoint = request.Endpoint?.Trim() ?? string.Empty;
        if (endpoint.Length is 0 or > 2048
            || !Uri.TryCreate(endpoint, UriKind.Absolute, out var uri)
            || !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            throw AppException.BadRequest("INVALID_SUBSCRIPTION", "La suscripción push no es válida.");
        }

        var p256dh = request.Keys?.P256dh?.Trim() ?? string.Empty;
        var auth = request.Keys?.Auth?.Trim() ?? string.Empty;
        if (p256dh.Length is 0 or > 256 || auth.Length is 0 or > 128)
        {
            throw AppException.BadRequest("INVALID_SUBSCRIPTION", "La suscripción push no es válida.");
        }

        return (endpoint, p256dh, auth);
    }

    public static PushPayload BuildPayload(IReadOnlyList<ReminderItem> items)
    {
        var cards = items.Where(item => item.Kind == "card").ToList();
        var debtItems = items.Where(item => item.Kind == "debt").ToList();
        string title;
        string body;
        if (items.Count == 1)
        {
            var only = items[0];
            title = only.Kind == "card" ? "Pago de tarjeta mañana" : "Pago de deuda mañana";
            body = $"{only.Name.Trim()} vence mañana.";
        }
        else
        {
            title = "Vencimientos de pago mañana";
            var parts = new List<string>();
            if (cards.Count > 0)
            {
                parts.Add($"Tarjetas: {JoinNames(cards)}");
            }

            if (debtItems.Count > 0)
            {
                parts.Add($"Deudas: {JoinNames(debtItems)}");
            }

            body = string.Join(". ", parts) + ".";
        }

        var url = cards.Count == items.Count
            ? "/tarjetas"
            : debtItems.Count == items.Count && debtItems.All(item => item.Url == "/deudas")
                ? "/deudas"
                : "/calendario";
        return new PushPayload(title, body, url, $"cf-due-{items[0].DueDate:yyyyMMdd}");
    }

    private static string JoinNames(IReadOnlyList<ReminderItem> items)
    {
        const int maxNames = 3;
        var names = items
            .Select(item => item.Name.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (names.Count <= maxNames)
        {
            return string.Join(", ", names);
        }

        return $"{string.Join(", ", names.Take(maxNames))} y {names.Count - maxNames} más";
    }
}
