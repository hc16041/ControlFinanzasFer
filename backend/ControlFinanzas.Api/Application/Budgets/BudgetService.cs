using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Budgets;

public sealed class BudgetService(AppDbContext db, IClock clock)
{
    public async Task<BudgetListDto> ListAsync(string? monthText, CancellationToken cancellationToken)
    {
        var month = string.IsNullOrWhiteSpace(monthText) ? MonthText.Current(clock) : MonthText.Parse(monthText);
        var budgets = await db.Budgets.AsNoTracking()
            .Include(budget => budget.Category)
            .Where(budget => budget.PeriodMonth == month)
            .ToListAsync(cancellationToken);

        var spentByCategory = await SpendingByCategoryAsync(month, cancellationToken);
        var items = budgets
            .OrderBy(budget => budget.Category.Name)
            .Select(budget =>
            {
                var spent = Money.Normalize(spentByCategory.GetValueOrDefault(budget.CategoryId));
                return new BudgetItemDto(
                    budget.Id,
                    budget.CategoryId,
                    budget.Category.Name,
                    budget.Amount,
                    spent,
                    Money.Normalize(budget.Amount - spent));
            })
            .ToList();

        var totalBudgeted = Money.Normalize(items.Sum(item => item.Amount));
        var totalSpent = Money.Normalize(items.Sum(item => item.Spent));
        return new BudgetListDto(
            MonthText.Format(month),
            items,
            totalBudgeted,
            totalSpent,
            Money.Normalize(totalBudgeted - totalSpent));
    }

    public async Task<BudgetItemDto> UpsertAsync(SaveBudgetRequest request, CancellationToken cancellationToken)
    {
        var month = MonthText.Parse(request.Month);
        if (request.CategoryId is null || request.CategoryId == Guid.Empty)
        {
            throw AppException.BadRequest("CATEGORY_REQUIRED", "La categoría es obligatoria.");
        }

        var amount = Money.RequirePositive(request.Amount);
        var category = await db.Categories.FirstOrDefaultAsync(item => item.Id == request.CategoryId.Value, cancellationToken)
            ?? throw AppException.BadRequest("CATEGORY_NOT_FOUND", "La categoría no existe.");
        if (category.Kind != CategoryKind.Expense)
        {
            throw AppException.BadRequest("INVALID_CATEGORY_KIND", "El presupuesto debe ser de una categoría de gasto.");
        }

        if (category.IsArchived)
        {
            throw AppException.BadRequest("CATEGORY_ARCHIVED", "La categoría está archivada.");
        }

        var budget = await db.Budgets.FirstOrDefaultAsync(
            item => item.PeriodMonth == month && item.CategoryId == category.Id,
            cancellationToken);
        if (budget is null)
        {
            budget = new Budget
            {
                Id = Guid.NewGuid(),
                PeriodMonth = month,
                CategoryId = category.Id,
                Amount = amount,
                CreatedAtUtc = clock.UtcNow
            };
            db.Budgets.Add(budget);
        }
        else
        {
            budget.Amount = amount;
            budget.UpdatedAtUtc = clock.UtcNow;
        }

        await db.SaveChangesAsync(cancellationToken);
        var spent = await SpendingForCategoryAsync(month, category.Id, cancellationToken);
        return new BudgetItemDto(
            budget.Id,
            category.Id,
            category.Name,
            budget.Amount,
            spent,
            Money.Normalize(budget.Amount - spent));
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var budget = await db.Budgets.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("El presupuesto no existe.");
        db.Budgets.Remove(budget);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<CopyBudgetResultDto> CopyPreviousAsync(CopyPreviousBudgetRequest request, CancellationToken cancellationToken)
    {
        var month = MonthText.Parse(request.Month);
        var previousMonth = month.AddMonths(-1);
        var source = await db.Budgets.AsNoTracking()
            .Where(budget => budget.PeriodMonth == previousMonth)
            .ToListAsync(cancellationToken);
        var targetCategoryIds = (await db.Budgets.AsNoTracking()
                .Where(budget => budget.PeriodMonth == month)
                .Select(budget => budget.CategoryId)
                .ToListAsync(cancellationToken))
            .ToHashSet();

        var copied = 0;
        foreach (var item in source.Where(item => !targetCategoryIds.Contains(item.CategoryId)))
        {
            db.Budgets.Add(new Budget
            {
                Id = Guid.NewGuid(),
                PeriodMonth = month,
                CategoryId = item.CategoryId,
                Amount = item.Amount,
                CreatedAtUtc = clock.UtcNow
            });
            copied++;
        }

        if (copied > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new CopyBudgetResultDto(copied);
    }

    private async Task<Dictionary<Guid, decimal>> SpendingByCategoryAsync(DateOnly month, CancellationToken cancellationToken)
    {
        var start = month;
        var end = month.AddMonths(1);
        var expenses = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.Type == TransactionType.Expense &&
                movement.CategoryId != null &&
                movement.Date >= start &&
                movement.Date < end)
            .Select(movement => new { movement.CategoryId, movement.Amount })
            .ToListAsync(cancellationToken);
        return expenses
            .GroupBy(item => item.CategoryId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(item => item.Amount));
    }

    private async Task<decimal> SpendingForCategoryAsync(DateOnly month, Guid categoryId, CancellationToken cancellationToken)
    {
        var start = month;
        var end = month.AddMonths(1);
        var amounts = await db.Movements.AsNoTracking()
            .Where(movement =>
                movement.Type == TransactionType.Expense &&
                movement.CategoryId == categoryId &&
                movement.Date >= start &&
                movement.Date < end)
            .Select(movement => movement.Amount)
            .ToListAsync(cancellationToken);
        return Money.Normalize(amounts.Sum());
    }
}
