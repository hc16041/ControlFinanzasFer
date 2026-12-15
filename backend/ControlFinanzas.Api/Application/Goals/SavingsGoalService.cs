using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Goals;

public sealed class SavingsGoalService(AppDbContext db, IClock clock)
{
    public async Task<IReadOnlyList<SavingsGoalDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.SavingsGoals.AsNoTracking()
            .Include(goal => goal.Movements)
            .AsQueryable();
        if (!includeArchived)
        {
            query = query.Where(goal => !goal.IsArchived);
        }

        var goals = await query.ToListAsync(cancellationToken);
        return goals
            .OrderBy(goal => goal.IsArchived)
            .ThenBy(goal => goal.Name, StringComparer.OrdinalIgnoreCase)
            .Select(Map)
            .ToList();
    }

    public async Task<SavingsGoalDto> CreateAsync(SaveSavingsGoalRequest request, CancellationToken cancellationToken)
    {
        var (name, targetAmount, targetDate) = await ValidateAsync(request, null, cancellationToken);
        var goal = new SavingsGoal
        {
            Id = Guid.NewGuid(),
            Name = name,
            TargetAmount = targetAmount,
            TargetDate = targetDate,
            CreatedAtUtc = clock.UtcNow
        };
        db.SavingsGoals.Add(goal);
        await db.SaveChangesAsync(cancellationToken);
        return Map(goal);
    }

    public async Task<SavingsGoalDto> UpdateAsync(Guid id, SaveSavingsGoalRequest request, CancellationToken cancellationToken)
    {
        var goal = await db.SavingsGoals
            .Include(item => item.Movements)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La meta de ahorro no existe.");
        var (name, targetAmount, targetDate) = await ValidateAsync(request, goal, cancellationToken);
        goal.Name = name;
        goal.TargetAmount = targetAmount;
        goal.TargetDate = targetDate;
        goal.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(goal);
    }

    public async Task<SavingsGoalDto> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        var goal = await db.SavingsGoals
            .Include(item => item.Movements)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La meta de ahorro no existe.");
        goal.IsArchived = archived;
        goal.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(goal);
    }

    public async Task<SavingsGoalDto> AddMovementAsync(
        Guid id,
        SavingsGoalMovementType type,
        SavingsGoalAmountRequest request,
        CancellationToken cancellationToken)
    {
        var goal = await db.SavingsGoals
            .Include(item => item.Movements)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La meta de ahorro no existe.");
        if (goal.IsArchived)
        {
            throw AppException.BadRequest("GOAL_ARCHIVED", "La meta está archivada.");
        }

        var amount = Money.RequirePositive(request.Amount);
        if (type == SavingsGoalMovementType.Withdrawal)
        {
            var saved = ComputeSaved(goal.Movements);
            if (amount > saved)
            {
                throw AppException.BadRequest(
                    "INSUFFICIENT_GOAL_SAVINGS",
                    "No puedes retirar más de lo ahorrado en la meta.");
            }
        }

        var movement = new SavingsGoalMovement
        {
            Id = Guid.NewGuid(),
            GoalId = goal.Id,
            Type = type,
            Amount = amount,
            Date = request.Date ?? clock.Today,
            Note = InputText.NormalizeNote(request.Note),
            CreatedAtUtc = clock.UtcNow
        };
        db.SavingsGoalMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        return Map(goal);
    }

    private async Task<(string Name, decimal TargetAmount, DateOnly? TargetDate)> ValidateAsync(
        SaveSavingsGoalRequest request,
        SavingsGoal? existing,
        CancellationToken cancellationToken)
    {
        var name = InputText.RequireName(request.Name);
        var targetAmount = Money.RequirePositive(request.TargetAmount);
        var names = await db.SavingsGoals.AsNoTracking()
            .Where(goal => !goal.IsArchived && (existing == null || goal.Id != existing.Id))
            .Select(goal => goal.Name)
            .ToListAsync(cancellationToken);
        if (names.Any(existingName => string.Equals(existingName.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            throw AppException.Conflict("SAVINGS_GOAL_NAME_TAKEN", "Ya existe una meta con ese nombre.");
        }

        return (name, targetAmount, request.TargetDate);
    }

    private static decimal ComputeSaved(IEnumerable<SavingsGoalMovement> movements)
    {
        var saved = movements.Sum(movement =>
            movement.Type == SavingsGoalMovementType.Contribution ? movement.Amount : -movement.Amount);
        return Money.Normalize(saved);
    }

    private static SavingsGoalDto Map(SavingsGoal goal)
    {
        var saved = ComputeSaved(goal.Movements);
        var remaining = Money.Normalize(goal.TargetAmount - saved);
        var progress = goal.TargetAmount > 0m
            ? Math.Round(saved / goal.TargetAmount, 4, MidpointRounding.AwayFromZero)
            : 0m;
        var movements = goal.Movements
            .OrderByDescending(movement => movement.Date)
            .ThenByDescending(movement => movement.CreatedAtUtc)
            .Select(movement => new SavingsGoalMovementDto(
                movement.Id,
                EnumText.ToApi(movement.Type),
                movement.Amount,
                movement.Date,
                movement.Note))
            .ToList();
        return new SavingsGoalDto(
            goal.Id,
            goal.Name,
            goal.TargetAmount,
            goal.TargetDate,
            saved,
            remaining,
            progress,
            goal.IsArchived,
            movements);
    }
}
