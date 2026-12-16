using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Calendar;

public sealed class RecurringRuleService(AppDbContext db, IClock clock)
{
    public async Task<IReadOnlyList<RecurringRuleDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.RecurringRules.AsNoTracking()
            .Include(rule => rule.Category)
            .Include(rule => rule.Account)
            .Include(rule => rule.Debt)
            .AsQueryable();
        if (!includeArchived)
        {
            query = query.Where(rule => !rule.IsArchived);
        }

        var rules = await query.ToListAsync(cancellationToken);
        return rules
            .OrderBy(rule => rule.IsArchived)
            .ThenBy(rule => rule.Kind)
            .ThenBy(rule => rule.Name, StringComparer.OrdinalIgnoreCase)
            .Select(Map)
            .ToList();
    }

    public async Task<RecurringRuleDto> CreateAsync(RecurringRuleRequest request, CancellationToken cancellationToken)
    {
        var validated = await ValidateAsync(request, null, cancellationToken);
        var rule = new RecurringRule
        {
            Id = Guid.NewGuid(),
            Name = validated.Name,
            Kind = validated.Kind,
            Amount = validated.Amount,
            CategoryId = validated.Category.Id,
            AccountId = validated.Account?.Id,
            DaysCsv = validated.DaysCsv,
            WeekdaysCsv = validated.WeekdaysCsv,
            DayAmountsJson = validated.DayAmountsJson,
            DebtId = validated.Debt?.Id,
            CreatedAtUtc = clock.UtcNow
        };
        rule.Category = validated.Category;
        rule.Account = validated.Account;
        rule.Debt = validated.Debt;
        db.RecurringRules.Add(rule);
        await db.SaveChangesAsync(cancellationToken);
        return Map(rule);
    }

    public async Task<RecurringRuleDto> UpdateAsync(Guid id, RecurringRuleRequest request, CancellationToken cancellationToken)
    {
        var rule = await db.RecurringRules
            .Include(item => item.Category)
            .Include(item => item.Account)
            .Include(item => item.Debt)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La regla no existe.");

        var validated = await ValidateAsync(request, rule, cancellationToken);
        rule.Name = validated.Name;
        rule.Kind = validated.Kind;
        rule.Amount = validated.Amount;
        rule.CategoryId = validated.Category.Id;
        rule.Category = validated.Category;
        rule.AccountId = validated.Account?.Id;
        rule.Account = validated.Account;
        rule.DaysCsv = validated.DaysCsv;
        rule.WeekdaysCsv = validated.WeekdaysCsv;
        rule.DayAmountsJson = validated.DayAmountsJson;
        rule.DebtId = validated.Debt?.Id;
        rule.Debt = validated.Debt;
        rule.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(rule);
    }

    public async Task<RecurringRuleDto> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        var rule = await db.RecurringRules
            .Include(item => item.Category)
            .Include(item => item.Account)
            .Include(item => item.Debt)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La regla no existe.");
        rule.IsArchived = archived;
        rule.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(rule);
    }

    private async Task<ValidatedRule> ValidateAsync(
        RecurringRuleRequest request,
        RecurringRule? existing,
        CancellationToken cancellationToken)
    {
        var name = InputText.RequireName(request.Name);
        var kind = EnumText.ParseRecurringRuleKind(request.Kind);

        if (request.CategoryId is null || request.CategoryId == Guid.Empty)
        {
            throw AppException.BadRequest("CATEGORY_REQUIRED", "La categoría es obligatoria.");
        }

        var category = await db.Categories.FirstOrDefaultAsync(
            item => item.Id == request.CategoryId.Value,
            cancellationToken)
            ?? throw AppException.BadRequest("CATEGORY_NOT_FOUND", "La categoría no existe.");
        if (category.Kind != CategoryKind.Expense)
        {
            throw AppException.BadRequest("INVALID_CATEGORY_KIND", "La categoría debe ser de gasto.");
        }

        if (category.IsArchived && category.Id != existing?.CategoryId)
        {
            throw AppException.BadRequest("CATEGORY_ARCHIVED", "La categoría está archivada.");
        }

        Account? account = null;
        if (request.AccountId is Guid accountId && accountId != Guid.Empty)
        {
            account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == accountId, cancellationToken)
                ?? throw AppException.BadRequest("ACCOUNT_NOT_FOUND", "La cuenta no existe.");
            if (account.IsArchived && account.Id != existing?.AccountId)
            {
                throw AppException.BadRequest("ACCOUNT_ARCHIVED", "La cuenta está archivada.");
            }
        }

        Debt? debt = null;
        if (request.DebtId is Guid debtId && debtId != Guid.Empty)
        {
            if (kind != RecurringRuleKind.Debt)
            {
                throw AppException.BadRequest(
                    "INVALID_DEBT_LINK",
                    "Solo las cuotas de deuda pueden vincularse a una deuda.");
            }

            debt = await db.Debts.FirstOrDefaultAsync(item => item.Id == debtId, cancellationToken)
                ?? throw AppException.BadRequest("DEBT_NOT_FOUND", "La deuda vinculada no existe.");
            if (debt.Kind == DebtKind.Card)
            {
                throw AppException.BadRequest(
                    "INVALID_DEBT_LINK",
                    "Las tarjetas de crédito no se vinculan a cuotas del calendario.");
            }

            if (debt.IsArchived && debt.Id != existing?.DebtId)
            {
                throw AppException.BadRequest("DEBT_ARCHIVED", "La deuda vinculada está archivada.");
            }
        }

        var dayAmounts = NormalizeDayAmounts(request.DayAmounts);
        if (dayAmounts.Count > 0)
        {
            if (request.Weekdays is { Length: > 0 })
            {
                throw AppException.BadRequest(
                    "INVALID_SCHEDULE",
                    "Los montos por día solo aplican a días del mes.");
            }

            var customDays = dayAmounts.Select(item => item.Day).OrderBy(day => day).ToList();
            var customAmount = Money.Normalize(dayAmounts.Sum(item => item.Total));
            return new ValidatedRule(
                name,
                kind,
                customAmount,
                category,
                account,
                string.Join(",", customDays),
                null,
                RuleSchedule.SerializeDayAmounts(dayAmounts),
                debt);
        }

        var amount = Money.RequirePositive(request.Amount);
        var days = NormalizeNumbers(request.Days, 1, 31, "Los días del mes deben estar entre 1 y 31.");
        var weekdays = NormalizeNumbers(request.Weekdays, 1, 7, "Los días de la semana deben estar entre 1 y 7.");
        if ((days.Count == 0) == (weekdays.Count == 0))
        {
            throw AppException.BadRequest(
                "INVALID_SCHEDULE",
                "Elige días del mes o días de la semana (uno de los dos).");
        }

        return new ValidatedRule(
            name,
            kind,
            amount,
            category,
            account,
            days.Count > 0 ? string.Join(",", days) : null,
            weekdays.Count > 0 ? string.Join(",", weekdays) : null,
            null,
            debt);
    }

    private static List<RuleDayAmount> NormalizeDayAmounts(RecurringRuleDayAmountRequest[]? values)
    {
        if (values is null || values.Length == 0)
        {
            return [];
        }

        if (values.Length > 31)
        {
            throw AppException.BadRequest("INVALID_SCHEDULE", "No puede haber más de 31 días.");
        }

        var normalized = new List<RuleDayAmount>();
        var seenDays = new HashSet<int>();
        foreach (var value in values)
        {
            if (value is null || value.Day < 1 || value.Day > 31)
            {
                throw AppException.BadRequest(
                    "INVALID_SCHEDULE",
                    "Los días del mes deben estar entre 1 y 31.");
            }

            if (!seenDays.Add(value.Day))
            {
                throw AppException.BadRequest(
                    "INVALID_SCHEDULE",
                    "No repitas días en los montos por día.");
            }

            if (value.GrossAmount is null)
            {
                throw AppException.BadRequest("INVALID_AMOUNT", "El gasto por día es obligatorio.");
            }

            var gross = Money.RequirePositive(value.GrossAmount);
            var discountRaw = value.Discount ?? 0m;
            if (discountRaw < 0m)
            {
                throw AppException.BadRequest("INVALID_AMOUNT", "El descuento no puede ser negativo.");
            }

            var discount = Money.Normalize(discountRaw);
            if (discount >= gross)
            {
                throw AppException.BadRequest(
                    "INVALID_AMOUNT",
                    "El descuento debe ser menor que el gasto.");
            }

            normalized.Add(new RuleDayAmount(value.Day, gross, discount));
        }

        return normalized.OrderBy(item => item.Day).ToList();
    }

    private static List<int> NormalizeNumbers(int[]? values, int min, int max, string errorMessage)
    {
        if (values is null || values.Length == 0)
        {
            return [];
        }

        var normalized = values.Distinct().OrderBy(value => value).ToList();
        if (normalized.Any(value => value < min || value > max))
        {
            throw AppException.BadRequest("INVALID_SCHEDULE", errorMessage);
        }

        return normalized;
    }

    public static RecurringRuleDto Map(RecurringRule rule) => new(
        rule.Id,
        rule.Name,
        EnumText.ToApi(rule.Kind),
        rule.Amount,
        rule.CategoryId,
        rule.Category?.Name ?? string.Empty,
        rule.AccountId,
        rule.Account?.Name,
        RuleSchedule.ParseCsv(rule.DaysCsv),
        RuleSchedule.ParseCsv(rule.WeekdaysCsv),
        rule.IsArchived,
        RuleSchedule.ParseDayAmounts(rule.DayAmountsJson)
            .Select(item => new RecurringRuleDayAmountDto(
                item.Day,
                item.GrossAmount,
                item.Discount,
                item.Total))
            .ToList(),
        rule.DebtId,
        rule.Debt?.Name);

    private sealed record ValidatedRule(
        string Name,
        RecurringRuleKind Kind,
        decimal Amount,
        Category Category,
        Account? Account,
        string? DaysCsv,
        string? WeekdaysCsv,
        string? DayAmountsJson,
        Debt? Debt);
}
