using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Transactions;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Accounts;

public sealed class AccountService(AppDbContext db, IClock clock)
{
    public async Task<IReadOnlyList<AccountDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.Accounts.AsNoTracking().AsQueryable();
        if (!includeArchived)
        {
            query = query.Where(account => !account.IsArchived);
        }

        var accounts = await query
            .OrderBy(account => account.Type)
            .ThenBy(account => account.Name)
            .ToListAsync(cancellationToken);
        var deltas = await ComputeDeltasAsync(cancellationToken);
        return accounts
            .Select(account => Map(account, account.OpeningBalance + deltas.GetValueOrDefault(account.Id)))
            .ToList();
    }

    public async Task<AccountDto> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La cuenta no existe.");
        var balance = await ComputeBalanceAsync(account, cancellationToken);
        return Map(account, balance);
    }

    public async Task<AccountDto> CreateAsync(CreateAccountRequest request, CancellationToken cancellationToken)
    {
        var name = InputText.RequireName(request.Name);
        var type = EnumText.ParseAccountType(request.Type);
        if (type == AccountType.Savings)
        {
            throw AppException.BadRequest(
                "SAVINGS_ACCOUNT_PROTECTED",
                "La cuenta de ahorro se crea automáticamente y no se puede duplicar.");
        }

        await EnsureUniqueNameAsync(name, null, cancellationToken);

        decimal openingBalance = 0m;
        decimal? creditLimit = null;
        int? cutoffDay = null;
        int? dueDay = null;

        if (type == AccountType.Card)
        {
            if (request.InitialAmount is decimal initialDebt)
            {
                if (initialDebt < 0m)
                {
                    throw AppException.BadRequest("INVALID_AMOUNT", "La deuda inicial no puede ser negativa.");
                }

                openingBalance = -Money.Normalize(initialDebt);
            }

            if (request.CreditLimit is decimal limit)
            {
                creditLimit = ValidateCreditLimit(limit);
            }

            cutoffDay = ValidateDay(request.CutoffDay, "día de corte");
            dueDay = ValidateDay(request.DueDay, "día de pago");
        }
        else
        {
            if (request.CreditLimit is not null || request.CutoffDay is not null || request.DueDay is not null)
            {
                throw AppException.BadRequest(
                    "INVALID_CARD_FIELDS",
                    "Solo las tarjetas aceptan límite, día de corte y día de pago.");
            }

            if (request.InitialAmount is decimal initialBalance)
            {
                openingBalance = Money.Normalize(initialBalance);
            }
        }

        var account = new Account
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = type,
            OpeningBalance = openingBalance,
            CreditLimit = creditLimit,
            CutoffDay = cutoffDay,
            DueDay = dueDay,
            CreatedAtUtc = clock.UtcNow
        };
        db.Accounts.Add(account);
        await db.SaveChangesAsync(cancellationToken);
        return Map(account, openingBalance);
    }

    public async Task<AccountDto> UpdateAsync(Guid id, UpdateAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La cuenta no existe.");
        var name = InputText.RequireName(request.Name);
        await EnsureUniqueNameAsync(name, account.Id, cancellationToken);

        if (account.Type == AccountType.Card)
        {
            account.CreditLimit = request.CreditLimit is decimal limit ? ValidateCreditLimit(limit) : null;
            account.CutoffDay = ValidateDay(request.CutoffDay, "día de corte");
            account.DueDay = ValidateDay(request.DueDay, "día de pago");
        }
        else if (request.CreditLimit is not null || request.CutoffDay is not null || request.DueDay is not null)
        {
            throw AppException.BadRequest(
                "INVALID_CARD_FIELDS",
                "Solo las tarjetas aceptan límite, día de corte y día de pago.");
        }

        account.Name = name;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(account.Id, cancellationToken);
    }

    public async Task<AccountDto> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La cuenta no existe.");

        if (account.Type == AccountType.Savings && archived)
        {
            throw AppException.BadRequest("SAVINGS_ACCOUNT_PROTECTED", "La cuenta de ahorro no se puede archivar.");
        }

        account.IsArchived = archived;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(account.Id, cancellationToken);
    }

    public async Task<AdjustAccountResultDto> AdjustBalanceAsync(Guid id, AdjustAccountRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La cuenta no existe.");
        if (account.IsArchived)
        {
            throw AppException.BadRequest("ACCOUNT_ARCHIVED", "La cuenta está archivada.");
        }

        if (request.ActualBalance is null)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El saldo real es obligatorio.");
        }

        var actual = Money.Normalize(request.ActualBalance.Value);
        if (account.Type == AccountType.Card && actual < 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "La deuda real no puede ser negativa.");
        }

        var targetBalance = account.Type == AccountType.Card ? -actual : actual;
        var currentBalance = await ComputeBalanceAsync(account, cancellationToken);
        var difference = Money.Normalize(targetBalance - currentBalance);
        if (difference == 0m)
        {
            throw AppException.Conflict("NO_ADJUSTMENT_NEEDED", "El saldo ya coincide con ese monto.");
        }

        var movement = new Movement
        {
            Id = Guid.NewGuid(),
            Type = TransactionType.Adjustment,
            Date = request.Date ?? clock.Today,
            Amount = Math.Abs(difference),
            FromAccountId = difference < 0m ? account.Id : null,
            ToAccountId = difference > 0m ? account.Id : null,
            CategoryId = null,
            Note = InputText.NormalizeNote(request.Note) ?? "Ajuste manual",
            CreatedAtUtc = clock.UtcNow
        };
        db.Movements.Add(movement);
        await db.SaveChangesAsync(cancellationToken);

        movement.FromAccount = movement.FromAccountId == account.Id ? account : null;
        movement.ToAccount = movement.ToAccountId == account.Id ? account : null;
        var updatedAccount = await GetAsync(account.Id, cancellationToken);
        return new AdjustAccountResultDto(TransactionMapper.Map(movement), updatedAccount);
    }

    private async Task<Dictionary<Guid, decimal>> ComputeDeltasAsync(CancellationToken cancellationToken)
    {
        var movements = await db.Movements.AsNoTracking()
            .Select(movement => new { movement.FromAccountId, movement.ToAccountId, movement.Amount })
            .ToListAsync(cancellationToken);
        var deltas = new Dictionary<Guid, decimal>();
        foreach (var movement in movements)
        {
            if (movement.FromAccountId is Guid fromId)
            {
                deltas[fromId] = deltas.GetValueOrDefault(fromId) - movement.Amount;
            }

            if (movement.ToAccountId is Guid toId)
            {
                deltas[toId] = deltas.GetValueOrDefault(toId) + movement.Amount;
            }
        }

        return deltas;
    }

    private async Task<decimal> ComputeBalanceAsync(Account account, CancellationToken cancellationToken)
    {
        var movements = await db.Movements.AsNoTracking()
            .Where(movement => movement.FromAccountId == account.Id || movement.ToAccountId == account.Id)
            .Select(movement => new { movement.FromAccountId, movement.ToAccountId, movement.Amount })
            .ToListAsync(cancellationToken);
        var delta = 0m;
        foreach (var movement in movements)
        {
            if (movement.FromAccountId == account.Id)
            {
                delta -= movement.Amount;
            }

            if (movement.ToAccountId == account.Id)
            {
                delta += movement.Amount;
            }
        }

        return Money.Normalize(account.OpeningBalance + delta);
    }

    private async Task EnsureUniqueNameAsync(string name, Guid? excludeId, CancellationToken cancellationToken)
    {
        var names = await db.Accounts.AsNoTracking()
            .Where(account => !account.IsArchived && (excludeId == null || account.Id != excludeId))
            .Select(account => account.Name)
            .ToListAsync(cancellationToken);
        if (names.Any(existing => string.Equals(existing.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            throw AppException.Conflict("ACCOUNT_NAME_TAKEN", "Ya existe una cuenta con ese nombre.");
        }
    }

    private static decimal ValidateCreditLimit(decimal value)
    {
        var normalized = Money.Normalize(value);
        if (normalized <= 0m)
        {
            throw AppException.BadRequest("INVALID_CREDIT_LIMIT", "El límite de la tarjeta debe ser mayor que cero.");
        }

        return normalized;
    }

    private static int? ValidateDay(int? day, string label)
    {
        if (day is null)
        {
            return null;
        }

        if (day < 1 || day > 31)
        {
            throw AppException.BadRequest("INVALID_DAY", $"El {label} debe estar entre 1 y 31.");
        }

        return day;
    }

    private AccountDto Map(Account account, decimal balance)
    {
        var normalizedBalance = Money.Normalize(balance);
        decimal? debt = null;
        decimal? availableCredit = null;
        DateOnly? nextCutoff = null;
        DateOnly? nextDue = null;

        if (account.Type == AccountType.Card)
        {
            debt = normalizedBalance < 0m ? -normalizedBalance : 0m;
            availableCredit = account.CreditLimit is decimal limit ? Money.Normalize(limit + normalizedBalance) : null;
            nextCutoff = account.CutoffDay is int cutoff ? NextOccurrence(cutoff, clock.Today) : null;
            nextDue = account.DueDay is int due ? NextOccurrence(due, clock.Today) : null;
        }

        return new AccountDto(
            account.Id,
            account.Name,
            EnumText.ToApi(account.Type),
            normalizedBalance,
            account.CreditLimit,
            account.CutoffDay,
            account.DueDay,
            account.IsArchived,
            debt,
            availableCredit,
            nextCutoff,
            nextDue);
    }

    private static DateOnly NextOccurrence(int day, DateOnly today)
    {
        var clamped = Math.Min(day, DateTime.DaysInMonth(today.Year, today.Month));
        if (clamped >= today.Day)
        {
            return new DateOnly(today.Year, today.Month, clamped);
        }

        var nextMonth = new DateOnly(today.Year, today.Month, 1).AddMonths(1);
        var nextDay = Math.Min(day, DateTime.DaysInMonth(nextMonth.Year, nextMonth.Month));
        return new DateOnly(nextMonth.Year, nextMonth.Month, nextDay);
    }
}
