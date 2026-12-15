using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Savings;

public sealed class SavingsService(
    AppDbContext db,
    IClock clock,
    AccountService accounts,
    TransactionService transactions)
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
        return new SavingsDto(
            accountDto,
            accountDto.Balance,
            movements);
    }

    public async Task<TransactionDto> AddEntryAsync(SavingsEntryRequest request, CancellationToken cancellationToken)
    {
        var savings = await GetSavingsAccountAsync(cancellationToken);
        var fromAccount = await RequireCounterpartAsync(
            request.FromAccountId,
            "La entrada debe salir de una cuenta de efectivo o banco.",
            cancellationToken);
        var amount = Money.RequirePositive(request.Amount);
        return await transactions.CreateAsync(
            new TransactionRequest(
                "transfer",
                amount,
                request.Date ?? clock.Today,
                fromAccount.Id,
                savings.Id,
                null,
                request.Note),
            cancellationToken);
    }

    public async Task<TransactionDto> WithdrawAsync(SavingsWithdrawalRequest request, CancellationToken cancellationToken)
    {
        var savings = await GetSavingsAccountAsync(cancellationToken);
        var toAccount = await RequireCounterpartAsync(
            request.ToAccountId,
            "La salida debe ir a una cuenta de efectivo o banco.",
            cancellationToken);
        var amount = Money.RequirePositive(request.Amount);
        return await transactions.CreateAsync(
            new TransactionRequest(
                "transfer",
                amount,
                request.Date ?? clock.Today,
                savings.Id,
                toAccount.Id,
                null,
                request.Note),
            cancellationToken);
    }

    private async Task<Account> GetSavingsAccountAsync(CancellationToken cancellationToken)
    {
        return await db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(account => account.Type == AccountType.Savings, cancellationToken)
            ?? throw new AppException("SAVINGS_NOT_FOUND", "No existe la cuenta de ahorro.", 500);
    }

    private async Task<Account> RequireCounterpartAsync(Guid? id, string message, CancellationToken cancellationToken)
    {
        if (id is null || id == Guid.Empty)
        {
            throw AppException.BadRequest("ACCOUNT_REQUIRED", message);
        }

        var account = await db.Accounts.AsNoTracking()
            .FirstOrDefaultAsync(item => item.Id == id.Value, cancellationToken);
        if (account is null ||
            account.IsArchived ||
            (account.Type != AccountType.Cash && account.Type != AccountType.Bank))
        {
            throw AppException.BadRequest("INVALID_SAVINGS_ACCOUNT", message);
        }

        return account;
    }
}
