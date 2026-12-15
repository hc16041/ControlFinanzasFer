using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Savings;

public sealed class SavingsService(
    AppDbContext db,
    IClock clock,
    AccountService accounts,
    TransactionService transactions,
    SavingsGoalService goals)
{
    public async Task<SavingsDto> GetAsync(CancellationToken cancellationToken)
    {
        var savings = await GetSavingsAccountAsync(cancellationToken);
        var accountDto = await accounts.GetAsync(savings.Id, cancellationToken);
        var loadedMovements = await db.Movements.AsNoTracking()
            .Include(movement => movement.FromAccount)
            .Include(movement => movement.ToAccount)
            .Include(movement => movement.Category)
            .Where(movement => movement.FromAccountId == savings.Id || movement.ToAccountId == savings.Id)
            .OrderByDescending(movement => movement.Date)
            .ToListAsync(cancellationToken);
        var movements = loadedMovements
            .OrderByDescending(movement => movement.Date)
            .ThenByDescending(movement => movement.CreatedAtUtc)
            .Select(TransactionMapper.Map)
            .ToList();
        return new SavingsDto(accountDto, accountDto.Balance, movements);
    }

    public async Task<TransactionDto> AddEntryAsync(SavingsEntryRequest request, CancellationToken cancellationToken)
    {
        var savings = await GetSavingsAccountAsync(cancellationToken);
        var amount = Money.RequirePositive(request.Amount);
        var date = request.Date ?? clock.Today;
        var note = InputText.NormalizeNote(request.Note);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var movement = await transactions.CreateAsync(
                new TransactionRequest(
                    "savings",
                    amount,
                    date,
                    null,
                    savings.Id,
                    null,
                    note),
                cancellationToken);
            await goals.ApplySavingsMovementAsync(
                request.GoalId,
                movement.Id,
                SavingsGoalMovementType.Contribution,
                amount,
                date,
                note,
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return movement;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<TransactionDto> WithdrawAsync(SavingsWithdrawalRequest request, CancellationToken cancellationToken)
    {
        var savings = await GetSavingsAccountAsync(cancellationToken);
        var amount = Money.RequirePositive(request.Amount);
        var date = request.Date ?? clock.Today;
        var note = InputText.NormalizeNote(request.Note);

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var movement = await transactions.CreateAsync(
                new TransactionRequest(
                    "savings",
                    amount,
                    date,
                    savings.Id,
                    null,
                    null,
                    note),
                cancellationToken);
            await goals.ApplySavingsMovementAsync(
                request.GoalId,
                movement.Id,
                SavingsGoalMovementType.Withdrawal,
                amount,
                date,
                note,
                cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return movement;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<Account> GetSavingsAccountAsync(CancellationToken cancellationToken)
    {
        return await db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(account => account.Type == AccountType.Savings, cancellationToken)
            ?? throw new AppException("SAVINGS_NOT_FOUND", "No existe la cuenta de ahorro.", 500);
    }
}
