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

    public async Task ApplySavingsMovementAsync(
        Guid? goalId,
        Guid movementId,
        SavingsGoalMovementType type,
        decimal amount,
        DateOnly date,
        string? note,
        CancellationToken cancellationToken,
        bool allowArchived = false)
    {
        SavingsGoal goal;
        if (goalId is Guid requestedGoalId)
        {
            goal = await db.SavingsGoals.FirstOrDefaultAsync(item => item.Id == requestedGoalId, cancellationToken)
                ?? throw AppException.BadRequest("GOAL_NOT_FOUND", "La meta de ahorro no existe.");
            if (goal.IsArchived && !allowArchived)
            {
                throw AppException.BadRequest("GOAL_ARCHIVED", "La meta está archivada.");
            }
        }
        else
        {
            var activeGoalIds = await db.SavingsGoals.AsNoTracking()
                .Where(item => !item.IsArchived)
                .Select(item => item.Id)
                .ToListAsync(cancellationToken);
            if (activeGoalIds.Count == 0)
            {
                return;
            }

            if (activeGoalIds.Count > 1)
            {
                throw AppException.BadRequest("GOAL_REQUIRED", "Elige la meta de ahorro.");
            }

            goal = await db.SavingsGoals.FirstAsync(item => item.Id == activeGoalIds[0], cancellationToken);
        }

        var appliedAmount = Money.Normalize(amount);
        if (type == SavingsGoalMovementType.Withdrawal)
        {
            var saved = await ComputeSavedAsync(goal.Id, cancellationToken);
            if (saved <= 0m)
            {
                return;
            }

            appliedAmount = Math.Min(saved, appliedAmount);
        }

        var movement = new SavingsGoalMovement
        {
            Id = Guid.NewGuid(),
            GoalId = goal.Id,
            MovementId = movementId,
            Type = type,
            Amount = appliedAmount,
            Date = date,
            Note = InputText.NormalizeNote(note)
                ?? (type == SavingsGoalMovementType.Contribution ? "Aporte desde Ahorro" : "Retiro desde Ahorro"),
            CreatedAtUtc = clock.UtcNow
        };
        db.SavingsGoalMovements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<decimal> ComputeSavedAsync(Guid goalId, CancellationToken cancellationToken)
    {
        var movements = await db.SavingsGoalMovements.AsNoTracking()
            .Where(movement => movement.GoalId == goalId)
            .Select(movement => new { movement.Type, movement.Amount })
            .ToListAsync(cancellationToken);
        var saved = movements.Sum(movement =>
            movement.Type == SavingsGoalMovementType.Contribution ? movement.Amount : -movement.Amount);
        return Math.Max(0m, Money.Normalize(saved));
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
        return Math.Max(0m, Money.Normalize(saved));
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
