using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Debts;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Transactions;

public sealed class TransactionService(AppDbContext db, IClock clock, SavingsGoalService goals)
{
    public async Task<TransactionListDto> ListAsync(
        DateOnly? from,
        DateOnly? to,
        Guid? accountId,
        Guid? categoryId,
        string? type,
        CancellationToken cancellationToken)
    {
        if (from is not null && to is not null && from > to)
        {
            throw AppException.BadRequest("INVALID_DATE_RANGE", "El rango de fechas no es válido.");
        }

        var query = db.Movements.AsNoTracking()
            .Include(movement => movement.FromAccount)
            .Include(movement => movement.ToAccount)
            .Include(movement => movement.Category)
            .AsQueryable();

        if (from is not null)
        {
            query = query.Where(movement => movement.Date >= from.Value);
        }

        if (to is not null)
        {
            query = query.Where(movement => movement.Date <= to.Value);
        }

        if (accountId is not null)
        {
            query = query.Where(movement =>
                movement.FromAccountId == accountId || movement.ToAccountId == accountId);
        }

        if (categoryId is not null)
        {
            query = query.Where(movement => movement.CategoryId == categoryId);
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            var parsedType = EnumText.ParseTransactionType(type);
            query = query.Where(movement => movement.Type == parsedType);
        }

        var movements = await query
            .OrderByDescending(movement => movement.Date)
            .ToListAsync(cancellationToken);
        movements = movements
            .OrderByDescending(movement => movement.Date)
            .ThenByDescending(movement => movement.CreatedAtUtc)
            .ToList();

        var items = movements.Select(TransactionMapper.Map).ToList();
        var totalExpenses = items.Where(item => item.Type == "expense").Sum(item => item.Amount);
        var totalIncome = items.Where(item => item.Type == "income").Sum(item => item.Amount);
        return new TransactionListDto(items, Money.Normalize(totalExpenses), Money.Normalize(totalIncome));
    }

    public async Task<TransactionDto> CreateAsync(TransactionRequest request, CancellationToken cancellationToken)
    {
        var type = EnumText.ParseTransactionType(request.Type);
        var amount = Money.RequirePositive(request.Amount);
        var date = request.Date ?? clock.Today;
        var note = InputText.NormalizeNote(request.Note);

        var (fromAccount, toAccount, category) = await ValidateAccountsAndCategoryAsync(
            type,
            request,
            existing: null,
            cancellationToken);

        var movement = new Movement
        {
            Id = Guid.NewGuid(),
            Type = type,
            Date = date,
            Amount = amount,
            FromAccountId = fromAccount?.Id,
            ToAccountId = toAccount?.Id,
            CategoryId = category?.Id,
            Note = note,
            CreatedAtUtc = clock.UtcNow
        };
        movement.FromAccount = fromAccount;
        movement.ToAccount = toAccount;
        movement.Category = category;

        db.Movements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);
        return TransactionMapper.Map(movement);
    }

    public async Task<TransactionDto> UpdateAsync(Guid id, TransactionRequest request, CancellationToken cancellationToken)
    {
        var movement = await db.Movements
            .Include(item => item.FromAccount)
            .Include(item => item.ToAccount)
            .Include(item => item.Category)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("El movimiento no existe.");

        var type = EnumText.ParseTransactionType(request.Type);
        if (type != movement.Type)
        {
            throw AppException.BadRequest("TRANSACTION_TYPE_IMMUTABLE", "No se puede cambiar el tipo de un movimiento.");
        }

        var amount = Money.RequirePositive(request.Amount);
        var date = request.Date ?? movement.Date;
        var note = InputText.NormalizeNote(request.Note);

        var (fromAccount, toAccount, category) = await ValidateAccountsAndCategoryAsync(
            type,
            request,
            existing: movement,
            cancellationToken);

        var linkedGoalMovements = movement.Type == TransactionType.Savings
            ? await db.SavingsGoalMovements
                .Where(item => item.MovementId == movement.Id)
                .ToListAsync(cancellationToken)
            : [];
        Guid? linkedGoalId = linkedGoalMovements.Count > 0 ? linkedGoalMovements[0].GoalId : null;

        var linkedDebtPayment = await db.DebtPayments
            .Include(item => item.Debt)
            .ThenInclude(debt => debt!.Payments)
            .Include(item => item.Debt)
            .ThenInclude(debt => debt!.Adjustments)
            .FirstOrDefaultAsync(item => item.MovementId == movement.Id, cancellationToken);
        DateOnly? linkedDebtPaymentDate = null;
        if (linkedDebtPayment is not null)
        {
            var debt = linkedDebtPayment.Debt
                ?? throw new InvalidOperationException("Linked debt payment has no debt.");
            linkedDebtPaymentDate = date > clock.Today ? clock.Today : date;
            if (linkedDebtPaymentDate < debt.BalanceDate)
            {
                throw AppException.BadRequest(
                    "INVALID_DATE",
                    "La fecha del pago no puede ser anterior a la fecha del saldo de la deuda vinculada.");
            }

            var candidate = new DebtPayment
            {
                Id = linkedDebtPayment.Id,
                DebtId = linkedDebtPayment.DebtId,
                MovementId = linkedDebtPayment.MovementId,
                Amount = amount,
                Date = linkedDebtPaymentDate.Value,
                Note = note,
                CreatedAtUtc = linkedDebtPayment.CreatedAtUtc
            };
            var ledger = DebtCalculator.CalculateLedger(
                debt.InitialBalance,
                debt.AnnualRate,
                debt.BalanceDate,
                debt.Payments.Where(item => item.Id != linkedDebtPayment.Id).Append(candidate),
                clock.Today,
                debt.Adjustments);
            var entry = ledger.Entries.FirstOrDefault(item => item.PaymentId == linkedDebtPayment.Id);
            if (entry is null || entry.Unapplied > 0m)
            {
                throw AppException.BadRequest(
                    "PAYMENT_EXCEEDS_BALANCE",
                    "El pago excede el saldo de la deuda vinculada a esa fecha.");
            }
        }

        movement.Amount = amount;
        movement.Date = date;
        movement.Note = note;
        movement.FromAccountId = fromAccount?.Id;
        movement.ToAccountId = toAccount?.Id;
        movement.CategoryId = category?.Id;
        movement.FromAccount = fromAccount;
        movement.ToAccount = toAccount;
        movement.Category = category;
        movement.UpdatedAtUtc = clock.UtcNow;
        if (linkedDebtPayment is not null && linkedDebtPaymentDate is DateOnly debtPaymentDate)
        {
            linkedDebtPayment.Amount = amount;
            linkedDebtPayment.Date = debtPaymentDate;
            linkedDebtPayment.Note = note;
            linkedDebtPayment.UpdatedAtUtc = clock.UtcNow;
        }

        await using var goalTransaction = linkedGoalId is null
            ? null
            : await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            if (linkedGoalMovements.Count > 0)
            {
                db.SavingsGoalMovements.RemoveRange(linkedGoalMovements);
            }

            await db.SaveChangesAsync(cancellationToken);

            if (linkedGoalId is Guid goalId)
            {
                var goalMovementType = movement.ToAccountId is not null
                    ? SavingsGoalMovementType.Contribution
                    : SavingsGoalMovementType.Withdrawal;
                await goals.ApplySavingsMovementAsync(
                    goalId,
                    movement.Id,
                    goalMovementType,
                    amount,
                    date,
                    note,
                    cancellationToken,
                    allowArchived: true);
                await goalTransaction!.CommitAsync(cancellationToken);
            }

            return TransactionMapper.Map(movement);
        }
        catch
        {
            if (goalTransaction is not null)
            {
                await goalTransaction.RollbackAsync(cancellationToken);
            }

            throw;
        }
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var movement = await db.Movements.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("El movimiento no existe.");
        if (movement.Type == TransactionType.Savings)
        {
            var linkedGoalMovements = await db.SavingsGoalMovements
                .Where(item => item.MovementId == movement.Id)
                .ToListAsync(cancellationToken);
            if (linkedGoalMovements.Count > 0)
            {
                db.SavingsGoalMovements.RemoveRange(linkedGoalMovements);
            }
        }

        var linkedDebtPayments = await db.DebtPayments
            .Where(item => item.MovementId == movement.Id)
            .ToListAsync(cancellationToken);
        if (linkedDebtPayments.Count > 0)
        {
            db.DebtPayments.RemoveRange(linkedDebtPayments);
        }

        db.Movements.Remove(movement);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<(Account? From, Account? To, Category? Category)> ValidateAccountsAndCategoryAsync(
        TransactionType type,
        TransactionRequest request,
        Movement? existing,
        CancellationToken cancellationToken)
    {
        Account? fromAccount = null;
        Account? toAccount = null;
        Category? category = null;

        switch (type)
        {
            case TransactionType.Expense:
                if (request.ToAccountId is not null)
                {
                    throw AppException.BadRequest("INVALID_ACCOUNTS", "Un gasto no lleva cuenta de destino.");
                }

                fromAccount = await RequireAccountAsync(
                    request.FromAccountId,
                    "Un gasto debe tener una cuenta de origen.",
                    existing?.FromAccountId,
                    cancellationToken);
                category = await RequireCategoryAsync(
                    request.CategoryId,
                    CategoryKind.Expense,
                    "Un gasto debe tener una categoría de gasto.",
                    existing?.CategoryId,
                    cancellationToken);
                break;

            case TransactionType.Income:
                if (request.FromAccountId is not null)
                {
                    throw AppException.BadRequest("INVALID_ACCOUNTS", "Un ingreso no lleva cuenta de origen.");
                }

                toAccount = await RequireAccountAsync(
                    request.ToAccountId,
                    "Un ingreso debe tener una cuenta de destino.",
                    existing?.ToAccountId,
                    cancellationToken);
                if (request.CategoryId is not null)
                {
                    category = await RequireCategoryAsync(
                        request.CategoryId,
                        CategoryKind.Income,
                        "La categoría no es de ingreso.",
                        existing?.CategoryId,
                        cancellationToken);
                }

                break;

            case TransactionType.Transfer:
                fromAccount = await RequireAccountAsync(
                    request.FromAccountId,
                    "Una transferencia debe tener una cuenta de origen.",
                    existing?.FromAccountId,
                    cancellationToken);
                toAccount = await RequireAccountAsync(
                    request.ToAccountId,
                    "Una transferencia debe tener una cuenta de destino.",
                    existing?.ToAccountId,
                    cancellationToken);
                if (fromAccount.Id == toAccount.Id)
                {
                    throw AppException.BadRequest("SAME_ACCOUNT", "La cuenta de origen y destino deben ser diferentes.");
                }

                if (request.CategoryId is not null)
                {
                    throw AppException.BadRequest("INVALID_CATEGORY", "Una transferencia no lleva categoría.");
                }

                break;

            case TransactionType.Adjustment:
                if (request.CategoryId is not null)
                {
                    throw AppException.BadRequest("INVALID_CATEGORY", "Un ajuste no lleva categoría.");
                }

                var hasFrom = request.FromAccountId is not null;
                var hasTo = request.ToAccountId is not null;
                if (hasFrom == hasTo)
                {
                    throw AppException.BadRequest("INVALID_ACCOUNTS", "Un ajuste debe afectar exactamente una cuenta.");
                }

                if (hasFrom)
                {
                    fromAccount = await RequireAccountAsync(
                        request.FromAccountId,
                        "La cuenta no existe.",
                        existing?.FromAccountId,
                        cancellationToken);
                }
                else
                {
                    toAccount = await RequireAccountAsync(
                        request.ToAccountId,
                        "La cuenta no existe.",
                        existing?.ToAccountId,
                        cancellationToken);
                }

                break;

            case TransactionType.Savings:
                if (request.CategoryId is not null)
                {
                    throw AppException.BadRequest("INVALID_CATEGORY", "Un movimiento de ahorro no lleva categoría.");
                }

                var hasSavingsFrom = request.FromAccountId is not null;
                var hasSavingsTo = request.ToAccountId is not null;
                if (hasSavingsFrom == hasSavingsTo)
                {
                    throw AppException.BadRequest(
                        "INVALID_ACCOUNTS",
                        "Un movimiento de ahorro debe afectar exactamente la cuenta de ahorro.");
                }

                if (hasSavingsFrom)
                {
                    fromAccount = await RequireAccountAsync(
                        request.FromAccountId,
                        "La cuenta no existe.",
                        existing?.FromAccountId,
                        cancellationToken);
                    if (fromAccount.Type != AccountType.Savings)
                    {
                        throw AppException.BadRequest("INVALID_ACCOUNTS", "La cuenta debe ser la cuenta de ahorro.");
                    }
                }
                else
                {
                    toAccount = await RequireAccountAsync(
                        request.ToAccountId,
                        "La cuenta no existe.",
                        existing?.ToAccountId,
                        cancellationToken);
                    if (toAccount.Type != AccountType.Savings)
                    {
                        throw AppException.BadRequest("INVALID_ACCOUNTS", "La cuenta debe ser la cuenta de ahorro.");
                    }
                }

                break;
        }

        return (fromAccount, toAccount, category);
    }

    private async Task<Account> RequireAccountAsync(
        Guid? id,
        string requiredMessage,
        Guid? allowedArchivedId,
        CancellationToken cancellationToken)
    {
        if (id is null || id == Guid.Empty)
        {
            throw AppException.BadRequest("ACCOUNT_REQUIRED", requiredMessage);
        }

        var account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == id.Value, cancellationToken)
            ?? throw AppException.BadRequest("ACCOUNT_NOT_FOUND", "La cuenta no existe.");
        if (account.IsArchived && account.Id != allowedArchivedId)
        {
            throw AppException.BadRequest("ACCOUNT_ARCHIVED", "La cuenta está archivada.");
        }

        return account;
    }

    private async Task<Category> RequireCategoryAsync(
        Guid? id,
        CategoryKind requiredKind,
        string missingMessage,
        Guid? allowedArchivedId,
        CancellationToken cancellationToken)
    {
        if (id is null || id == Guid.Empty)
        {
            throw AppException.BadRequest("CATEGORY_REQUIRED", missingMessage);
        }

        var category = await db.Categories.FirstOrDefaultAsync(item => item.Id == id.Value, cancellationToken)
            ?? throw AppException.BadRequest("CATEGORY_NOT_FOUND", "La categoría no existe.");
        if (category.Kind != requiredKind)
        {
            throw AppException.BadRequest("INVALID_CATEGORY_KIND", missingMessage);
        }

        if (category.IsArchived && category.Id != allowedArchivedId)
        {
            throw AppException.BadRequest("CATEGORY_ARCHIVED", "La categoría está archivada.");
        }

        return category;
    }
}
