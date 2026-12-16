using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Reports;

public sealed class ReportService(AppDbContext db, IClock clock, AccountService accounts)
{
    public async Task<SummaryReportDto> GetSummaryAsync(string? monthText, CancellationToken cancellationToken)
    {
        var month = string.IsNullOrWhiteSpace(monthText) ? MonthText.Current(clock) : MonthText.Parse(monthText);
        var previousMonth = month.AddMonths(-1);
        var nextMonth = month.AddMonths(1);

        var movements = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.Date >= previousMonth &&
                movement.Date < nextMonth &&
                (movement.Type == TransactionType.Expense || movement.Type == TransactionType.Income))
            .Select(movement => new { movement.Type, movement.Amount, movement.Date, movement.CategoryId })
            .ToListAsync(cancellationToken);
        var categories = await db.Categories.AsNoTracking()
            .Select(category => new { category.Id, category.Name })
            .ToListAsync(cancellationToken);
        var namesById = categories.ToDictionary(category => category.Id, category => category.Name);

        var totalExpenses = 0m;
        var totalIncome = 0m;
        var totalPreviousExpenses = 0m;
        var currentByCategory = new Dictionary<Guid, decimal>();
        var previousByCategory = new Dictionary<Guid, decimal>();

        foreach (var movement in movements)
        {
            if (movement.Type == TransactionType.Expense)
            {
                if (movement.Date >= month)
                {
                    totalExpenses += movement.Amount;
                    if (movement.CategoryId is Guid categoryId)
                    {
                        currentByCategory[categoryId] = currentByCategory.GetValueOrDefault(categoryId) + movement.Amount;
                    }
                }
                else
                {
                    totalPreviousExpenses += movement.Amount;
                    if (movement.CategoryId is Guid categoryId)
                    {
                        previousByCategory[categoryId] = previousByCategory.GetValueOrDefault(categoryId) + movement.Amount;
                    }
                }
            }
            else if (movement.Date >= month)
            {
                totalIncome += movement.Amount;
            }
        }

        var categoryItems = currentByCategory.Keys
            .Union(previousByCategory.Keys)
            .OrderByDescending(id => currentByCategory.GetValueOrDefault(id))
            .ThenByDescending(id => previousByCategory.GetValueOrDefault(id))
            .ThenBy(id => namesById.GetValueOrDefault(id, string.Empty), StringComparer.OrdinalIgnoreCase)
            .Select(id =>
            {
                var amount = Money.Normalize(currentByCategory.GetValueOrDefault(id));
                var previousAmount = Money.Normalize(previousByCategory.GetValueOrDefault(id));
                return new CategorySpendingDto(
                    id,
                    namesById.GetValueOrDefault(id, "Sin categoría"),
                    amount,
                    previousAmount,
                    Money.Normalize(amount - previousAmount));
            })
            .ToList();

        return new SummaryReportDto(
            MonthText.Format(month),
            Money.Normalize(totalExpenses),
            Money.Normalize(totalIncome),
            Money.Normalize(totalIncome - totalExpenses),
            Money.Normalize(totalPreviousExpenses),
            categoryItems);
    }

    public async Task<EvolutionReportDto> GetEvolutionAsync(string? toMonthText, int? months, CancellationToken cancellationToken)
    {
        var endMonth = string.IsNullOrWhiteSpace(toMonthText) ? MonthText.Current(clock) : MonthText.Parse(toMonthText);
        var count = months ?? 12;
        if (count < 1 || count > 24)
        {
            throw AppException.BadRequest("INVALID_MONTHS", "La cantidad de meses debe estar entre 1 y 24.");
        }

        var startMonth = endMonth.AddMonths(-(count - 1));
        var nextMonth = endMonth.AddMonths(1);
        var movements = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.Date >= startMonth &&
                movement.Date < nextMonth &&
                (movement.Type == TransactionType.Expense || movement.Type == TransactionType.Income))
            .Select(movement => new { movement.Type, movement.Amount, movement.Date })
            .ToListAsync(cancellationToken);

        var items = new List<EvolutionItemDto>();
        for (var index = 0; index < count; index++)
        {
            var month = startMonth.AddMonths(index);
            var monthEnd = month.AddMonths(1);
            var monthMovements = movements.Where(movement => movement.Date >= month && movement.Date < monthEnd).ToList();
            var expenses = Money.Normalize(monthMovements
                .Where(movement => movement.Type == TransactionType.Expense)
                .Sum(movement => movement.Amount));
            var income = Money.Normalize(monthMovements
                .Where(movement => movement.Type == TransactionType.Income)
                .Sum(movement => movement.Amount));
            items.Add(new EvolutionItemDto(MonthText.Format(month), expenses, income, Money.Normalize(income - expenses)));
        }

        return new EvolutionReportDto(items);
    }

    public async Task<CardsReportDto> GetCardsReportAsync(string? monthText, CancellationToken cancellationToken)
    {
        var month = string.IsNullOrWhiteSpace(monthText) ? MonthText.Current(clock) : MonthText.Parse(monthText);
        var nextMonth = month.AddMonths(1);
        var accountList = await accounts.ListAsync(false, cancellationToken);
        var cards = accountList.Where(account => account.Type == "card").ToList();

        var movements = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.Date >= month &&
                movement.Date < nextMonth &&
                (movement.Type == TransactionType.Expense || movement.Type == TransactionType.Transfer))
            .Select(movement => new { movement.Type, movement.Amount, movement.FromAccountId, movement.ToAccountId })
            .ToListAsync(cancellationToken);

        var items = cards
            .Select(card =>
            {
                var charges = Money.Normalize(movements
                    .Where(movement => movement.Type == TransactionType.Expense && movement.FromAccountId == card.Id)
                    .Sum(movement => movement.Amount));
                var payments = Money.Normalize(movements
                    .Where(movement => movement.Type == TransactionType.Transfer && movement.ToAccountId == card.Id)
                    .Sum(movement => movement.Amount));
                return new CardReportItemDto(
                    card.Id,
                    card.Name,
                    card.Debt ?? 0m,
                    card.CreditLimit,
                    card.AvailableCredit,
                    charges,
                    payments);
            })
            .ToList();

        return new CardsReportDto(
            MonthText.Format(month),
            items,
            Money.Normalize(items.Sum(item => item.Debt)),
            Money.Normalize(items.Sum(item => item.CreditLimit ?? 0m)),
            Money.Normalize(items.Sum(item => item.AvailableCredit ?? 0m)),
            Money.Normalize(items.Sum(item => item.Charges)),
            Money.Normalize(items.Sum(item => item.Payments)));
    }
}
