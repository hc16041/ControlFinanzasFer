using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Debts;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Calendar;

public sealed class CalendarService(AppDbContext db, IClock clock, SavingsGoalService goals, DebtService debts)
{
    private const string SavingsCategoryName = "Ahorro";
    private static readonly Dictionary<string, int> TypeOrder = new()
    {
        ["debt"] = 0,
        ["cardPayment"] = 1,
        ["expense"] = 2,
        ["cardCutoff"] = 3
    };

    public async Task<CalendarDto> GetCalendarAsync(DateOnly? from, DateOnly? to, CancellationToken cancellationToken)
    {
        var currentMonth = new DateOnly(clock.Today.Year, clock.Today.Month, 1);
        var start = from ?? currentMonth;
        var end = to ?? currentMonth.AddMonths(13).AddDays(-1);
        if (end < start)
        {
            throw AppException.BadRequest("INVALID_DATE_RANGE", "El rango de fechas no es válido.");
        }

        var monthSpan = (end.Year - start.Year) * 12 + (end.Month - start.Month) + 1;
        if (monthSpan > 24)
        {
            throw AppException.BadRequest("INVALID_DATE_RANGE", "El rango máximo del calendario es de 24 meses.");
        }

        var rules = await db.RecurringRules.AsNoTracking()
            .Include(rule => rule.Category)
            .Where(rule => !rule.IsArchived)
            .ToListAsync(cancellationToken);
        var cards = await db.Accounts.AsNoTracking()
            .Where(account => account.Type == AccountType.Card && !account.IsArchived)
            .ToListAsync(cancellationToken);
        var paidRows = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.RecurringRuleId != null &&
                movement.OccurrenceDate != null &&
                movement.OccurrenceDate >= start &&
                movement.OccurrenceDate <= end)
            .Select(movement => new { RuleId = movement.RecurringRuleId!.Value, Date = movement.OccurrenceDate!.Value, movement.Id })
            .ToListAsync(cancellationToken);
        var paidByKey = paidRows
            .GroupBy(row => (row.RuleId, row.Date))
            .ToDictionary(group => group.Key, group => group.Select(item => item.Id).OrderBy(id => id).First());

        var events = new List<CalendarEventDto>();
        var cursor = new DateOnly(start.Year, start.Month, 1);
        var endMonth = new DateOnly(end.Year, end.Month, 1);
        while (cursor <= endMonth)
        {
            var lastDay = DateTime.DaysInMonth(cursor.Year, cursor.Month);
            foreach (var rule in rules)
            {
                foreach (var occurrence in RuleSchedule.ForMonth(rule, cursor.Year, cursor.Month))
                {
                    if (occurrence.Date < start || occurrence.Date > end)
                    {
                        continue;
                    }

                    var hasPaid = paidByKey.TryGetValue((rule.Id, occurrence.Date), out var transactionId);
                    events.Add(new CalendarEventDto(
                        occurrence.Date,
                        EnumText.ToApi(rule.Kind),
                        rule.Name,
                        occurrence.Amount,
                        occurrence.Detail,
                        rule.Id,
                        rule.CategoryId,
                        rule.AccountId,
                        null,
                        hasPaid,
                        hasPaid ? transactionId : null));
                }
            }

            foreach (var card in cards)
            {
                if (card.CutoffDay is int cutoffDay)
                {
                    var date = new DateOnly(cursor.Year, cursor.Month, Math.Min(cutoffDay, lastDay));
                    if (date >= start && date <= end)
                    {
                        events.Add(new CalendarEventDto(
                            date,
                            "cardCutoff",
                            $"Corte {card.Name}",
                            null,
                            "Fecha de corte",
                            null,
                            null,
                            null,
                            card.Id,
                            false,
                            null));
                    }
                }

                if (card.DueDay is int dueDay)
                {
                    var date = new DateOnly(cursor.Year, cursor.Month, Math.Min(dueDay, lastDay));
                    if (date >= start && date <= end)
                    {
                        events.Add(new CalendarEventDto(
                            date,
                            "cardPayment",
                            $"Pago {card.Name}",
                            null,
                            "Fecha límite de pago",
                            null,
                            null,
                            null,
                            card.Id,
                            false,
                            null));
                    }
                }
            }

            cursor = cursor.AddMonths(1);
        }

        var sorted = events
            .OrderBy(item => item.Date)
            .ThenBy(item => TypeOrder.GetValueOrDefault(item.Type, 99))
            .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var fixedTotal = Money.Normalize(rules
            .Where(rule => rule.Kind == RecurringRuleKind.Expense)
            .Sum(rule => rule.Amount));
        var debtTotal = Money.Normalize(rules
            .Where(rule => rule.Kind == RecurringRuleKind.Debt)
            .Sum(rule => rule.Amount));

        return new CalendarDto(
            sorted,
            fixedTotal,
            debtTotal,
            Money.Normalize(fixedTotal + debtTotal));
    }

    public async Task<PayCalendarResultDto> PayOccurrenceAsync(PayCalendarRequest request, CancellationToken cancellationToken)
    {
        if (request.RecurringRuleId is null || request.RecurringRuleId == Guid.Empty)
        {
            throw AppException.BadRequest("RULE_REQUIRED", "La regla es obligatoria.");
        }

        var rule = await db.RecurringRules
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == request.RecurringRuleId.Value, cancellationToken)
            ?? throw AppException.NotFound("La regla no existe.");
        if (rule.IsArchived)
        {
            throw AppException.BadRequest("RULE_ARCHIVED", "La regla está archivada.");
        }

        if (request.OccurrenceDate is null)
        {
            throw AppException.BadRequest("DATE_REQUIRED", "La fecha de la ocurrencia es obligatoria.");
        }

        var occurrenceDate = request.OccurrenceDate.Value;
        var amount = Money.RequirePositive(request.Amount);
        var isSavingsRule = string.Equals(
            rule.Category.Name.Trim(),
            SavingsCategoryName,
            StringComparison.OrdinalIgnoreCase);

        Account? account = null;
        if (!isSavingsRule)
        {
            if (request.FromAccountId is null || request.FromAccountId == Guid.Empty)
            {
                throw AppException.BadRequest("ACCOUNT_REQUIRED", "Elige una cuenta de origen.");
            }

            account = await db.Accounts.FirstOrDefaultAsync(
                item => item.Id == request.FromAccountId.Value,
                cancellationToken)
                ?? throw AppException.BadRequest("ACCOUNT_NOT_FOUND", "La cuenta no existe.");
            if (account.IsArchived)
            {
                throw AppException.BadRequest("ACCOUNT_ARCHIVED", "La cuenta está archivada.");
            }
        }

        if (rule.Category.Kind != CategoryKind.Expense)
        {
            throw AppException.BadRequest("INVALID_CATEGORY_KIND", "La categoría de la regla debe ser de gasto.");
        }

        if (rule.Category.IsArchived)
        {
            throw AppException.BadRequest("CATEGORY_ARCHIVED", "La categoría de la regla está archivada.");
        }

        var occurrences = RuleSchedule.ForMonth(rule, occurrenceDate.Year, occurrenceDate.Month);
        if (!occurrences.Any(item => item.Date == occurrenceDate))
        {
            throw AppException.BadRequest(
                "INVALID_OCCURRENCE",
                "La fecha no corresponde a una ocurrencia de la regla.");
        }

        var alreadyPaid = await db.Movements.AnyAsync(
            movement => movement.RecurringRuleId == rule.Id && movement.OccurrenceDate == occurrenceDate,
            cancellationToken);
        if (alreadyPaid)
        {
            throw AppException.Conflict("ALREADY_PAID", "Este pago ya está registrado.");
        }

        if (isSavingsRule)
        {
            return await PaySavingsOccurrenceAsync(
                rule,
                occurrenceDate,
                amount,
                request.GoalId,
                request.Note,
                cancellationToken);
        }

        var note = InputText.NormalizeNote(request.Note) ?? rule.Name;
        var movement = new Movement
        {
            Id = Guid.NewGuid(),
            Type = TransactionType.Expense,
            Date = occurrenceDate,
            Amount = amount,
            FromAccountId = account!.Id,
            CategoryId = rule.CategoryId,
            RecurringRuleId = rule.Id,
            OccurrenceDate = occurrenceDate,
            Note = note,
            CreatedAtUtc = clock.UtcNow
        };
        movement.FromAccount = account;
        movement.Category = rule.Category;
        movement.RecurringRule = rule;

        if (rule.Kind == RecurringRuleKind.Debt && rule.DebtId is Guid linkedDebtId)
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            try
            {
                db.Movements.Add(movement);
                await db.SaveChangesAsync(cancellationToken);
                await debts.AddPaymentFromMovementAsync(
                    linkedDebtId,
                    movement.Id,
                    amount,
                    occurrenceDate,
                    note,
                    cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return new PayCalendarResultDto(TransactionMapper.Map(movement));
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        db.Movements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        return new PayCalendarResultDto(TransactionMapper.Map(movement));
    }

    private async Task<PayCalendarResultDto> PaySavingsOccurrenceAsync(
        RecurringRule rule,
        DateOnly occurrenceDate,
        decimal amount,
        Guid? goalId,
        string? note,
        CancellationToken cancellationToken)
    {
        var savings = await db.Accounts.FirstOrDefaultAsync(
            account => account.Type == AccountType.Savings,
            cancellationToken)
            ?? throw new AppException("SAVINGS_NOT_FOUND", "No existe la cuenta de ahorro.", 500);

        var candidates = await db.Movements
            .Where(movement =>
                movement.Type == TransactionType.Savings &&
                movement.ToAccountId == savings.Id &&
                movement.Date == occurrenceDate &&
                movement.RecurringRuleId == null &&
                movement.OccurrenceDate == null)
            .ToListAsync(cancellationToken);
        candidates = candidates
            .OrderBy(movement => movement.CreatedAtUtc)
            .ThenBy(movement => movement.Id)
            .ToList();
        var existing = candidates.FirstOrDefault(movement => movement.Amount == amount)
            ?? candidates.FirstOrDefault();
        if (existing is not null)
        {
            existing.RecurringRuleId = rule.Id;
            existing.OccurrenceDate = occurrenceDate;
            existing.UpdatedAtUtc = clock.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
            existing.FromAccount = null;
            existing.ToAccount = savings;
            existing.Category = null;
            existing.RecurringRule = rule;
            return new PayCalendarResultDto(TransactionMapper.Map(existing));
        }

        var normalizedNote = InputText.NormalizeNote(note) ?? rule.Name;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var movement = new Movement
            {
                Id = Guid.NewGuid(),
                Type = TransactionType.Savings,
                Date = occurrenceDate,
                Amount = amount,
                FromAccountId = null,
                ToAccountId = savings.Id,
                CategoryId = null,
                RecurringRuleId = rule.Id,
                OccurrenceDate = occurrenceDate,
                Note = normalizedNote,
                CreatedAtUtc = clock.UtcNow
            };
            movement.ToAccount = savings;
            movement.RecurringRule = rule;
            db.Movements.Add(movement);
            await db.SaveChangesAsync(cancellationToken);
            await goals.ApplySavingsMovementAsync(
                goalId,
                movement.Id,
                SavingsGoalMovementType.Contribution,
                amount,
                occurrenceDate,
                normalizedNote,
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new PayCalendarResultDto(TransactionMapper.Map(movement));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
