using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Debts;

public sealed class DebtService(AppDbContext db, IClock clock, AccountService accounts)
{
    public async Task<IReadOnlyList<DebtDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.Debts.AsNoTracking()
            .Include(debt => debt.Account)
            .Include(debt => debt.Payments)
            .Include(debt => debt.Adjustments)
            .AsQueryable();
        if (!includeArchived)
        {
            query = query.Where(debt => !debt.IsArchived);
        }

        var debts = await query.ToListAsync(cancellationToken);
        var today = clock.Today;
        return debts
            .Select(debt => Map(debt, today))
            .OrderBy(debt => debt.IsArchived)
            .ThenBy(debt => debt.TotalBalance)
            .ThenBy(debt => debt.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<DebtDto> CreateAsync(SaveDebtRequest request, CancellationToken cancellationToken)
    {
        var validated = await ValidateAsync(request, null, cancellationToken);
        var debt = new Debt
        {
            Id = Guid.NewGuid(),
            Name = validated.Name,
            Kind = validated.Kind,
            AnnualRate = validated.AnnualRate,
            InitialBalance = validated.Balance,
            BalanceDate = validated.BalanceDate,
            MonthlyPayment = validated.MonthlyPayment,
            DueDay = validated.DueDay,
            AccountId = validated.Account?.Id,
            CreatedAtUtc = clock.UtcNow
        };
        debt.Account = validated.Account;
        db.Debts.Add(debt);
        await db.SaveChangesAsync(cancellationToken);
        return Map(debt, clock.Today);
    }

    public async Task<DebtDto> UpdateAsync(Guid id, SaveDebtRequest request, CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Account)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La deuda no existe.");

        var validated = await ValidateAsync(request, debt, cancellationToken);
        debt.Name = validated.Name;
        debt.Kind = validated.Kind;
        debt.AnnualRate = validated.AnnualRate;
        debt.InitialBalance = validated.Balance;
        debt.BalanceDate = validated.BalanceDate;
        debt.MonthlyPayment = validated.MonthlyPayment;
        debt.DueDay = validated.DueDay;
        debt.AccountId = validated.Account?.Id;
        debt.Account = validated.Account;
        debt.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(debt, clock.Today);
    }

    public async Task<DebtDto> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Account)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La deuda no existe.");
        debt.IsArchived = archived;
        debt.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Map(debt, clock.Today);
    }

    public async Task<DebtPaymentResultDto> AddPaymentAsync(
        Guid id,
        DebtPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var debt = await LoadForPaymentAsync(id, cancellationToken);
        var (amount, date, note) = ValidatePayment(debt, request);
        var payment = new DebtPayment
        {
            Id = Guid.NewGuid(),
            DebtId = debt.Id,
            Amount = amount,
            Date = date,
            Note = note,
            CreatedAtUtc = clock.UtcNow
        };

        var ledger = DebtCalculator.CalculateLedger(
            debt.InitialBalance,
            debt.AnnualRate,
            debt.BalanceDate,
            debt.Payments.Append(payment),
            clock.Today,
            debt.Adjustments);
        var entry = ledger.Entries.FirstOrDefault(item => item.PaymentId == payment.Id);
        if (entry is null || entry.Unapplied > 0m)
        {
            throw AppException.BadRequest(
                "PAYMENT_EXCEEDS_BALANCE",
                "El pago excede el saldo de la deuda a esa fecha.");
        }

        payment.Debt = debt;
        debt.Payments.Add(payment);
        db.DebtPayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);
        var mapped = Map(debt, clock.Today);
        return new DebtPaymentResultDto(
            mapped,
            mapped.Payments.FirstOrDefault(item => item.Id == payment.Id)
                ?? throw new InvalidOperationException("Payment was not mapped."));
    }

    public async Task<DebtPaymentResultDto> UpdatePaymentAsync(
        Guid debtId,
        Guid paymentId,
        DebtPaymentRequest request,
        CancellationToken cancellationToken)
    {
        var debt = await LoadForPaymentAsync(debtId, cancellationToken);
        var payment = debt.Payments.FirstOrDefault(item => item.Id == paymentId)
            ?? throw AppException.NotFound("El pago no existe.");
        if (payment.MovementId is not null)
        {
            throw AppException.BadRequest(
                "LINKED_TO_MOVEMENT",
                "Este pago viene del calendario; editalo desde Movimientos.");
        }

        var (amount, date, note) = ValidatePayment(debt, request);

        var candidate = new DebtPayment
        {
            Id = payment.Id,
            DebtId = payment.DebtId,
            Amount = amount,
            Date = date,
            Note = note,
            CreatedAtUtc = payment.CreatedAtUtc
        };
        var others = debt.Payments.Where(item => item.Id != paymentId).Append(candidate);
        var ledger = DebtCalculator.CalculateLedger(
            debt.InitialBalance,
            debt.AnnualRate,
            debt.BalanceDate,
            others,
            clock.Today,
            debt.Adjustments);
        var entry = ledger.Entries.FirstOrDefault(item => item.PaymentId == payment.Id);
        if (entry is null || entry.Unapplied > 0m)
        {
            throw AppException.BadRequest(
                "PAYMENT_EXCEEDS_BALANCE",
                "El pago excede el saldo de la deuda a esa fecha.");
        }

        payment.Amount = amount;
        payment.Date = date;
        payment.Note = note;
        payment.UpdatedAtUtc = clock.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        var mapped = Map(debt, clock.Today);
        return new DebtPaymentResultDto(
            mapped,
            mapped.Payments.FirstOrDefault(item => item.Id == payment.Id)
                ?? throw new InvalidOperationException("Payment was not mapped."));
    }

    public async Task<DebtDto> DeletePaymentAsync(
        Guid debtId,
        Guid paymentId,
        CancellationToken cancellationToken)
    {
        var debt = await LoadForPaymentAsync(debtId, cancellationToken);
        var payment = debt.Payments.FirstOrDefault(item => item.Id == paymentId)
            ?? throw AppException.NotFound("El pago no existe.");
        if (payment.MovementId is not null)
        {
            throw AppException.BadRequest(
                "LINKED_TO_MOVEMENT",
                "Este pago viene del calendario; eliminalo desde Movimientos.");
        }

        debt.Payments.Remove(payment);
        db.DebtPayments.Remove(payment);
        await db.SaveChangesAsync(cancellationToken);
        return Map(debt, clock.Today);
    }

    public async Task AddPaymentFromMovementAsync(
        Guid debtId,
        Guid movementId,
        decimal amount,
        DateOnly date,
        string? note,
        CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == debtId, cancellationToken)
            ?? throw AppException.BadRequest("DEBT_NOT_FOUND", "La deuda vinculada no existe.");
        if (debt.IsArchived)
        {
            throw AppException.BadRequest("DEBT_ARCHIVED", "La deuda vinculada está archivada.");
        }

        var normalizedDate = date > clock.Today ? clock.Today : date;
        if (normalizedDate < debt.BalanceDate)
        {
            throw AppException.BadRequest(
                "INVALID_DATE",
                "La fecha del pago no puede ser anterior a la fecha del saldo de la deuda vinculada.");
        }

        var normalizedAmount = Money.RequirePositive(amount);
        var normalizedNote = InputText.NormalizeNote(note);
        var payment = new DebtPayment
        {
            Id = Guid.NewGuid(),
            DebtId = debt.Id,
            MovementId = movementId,
            Amount = normalizedAmount,
            Date = normalizedDate,
            Note = normalizedNote,
            CreatedAtUtc = clock.UtcNow
        };
        var ledger = DebtCalculator.CalculateLedger(
            debt.InitialBalance,
            debt.AnnualRate,
            debt.BalanceDate,
            debt.Payments.Append(payment),
            clock.Today,
            debt.Adjustments);
        var entry = ledger.Entries.FirstOrDefault(item => item.PaymentId == payment.Id);
        if (entry is null || entry.Unapplied > 0m)
        {
            throw AppException.BadRequest(
                "PAYMENT_EXCEEDS_BALANCE",
                "El pago excede el saldo de la deuda vinculada a esa fecha.");
        }

        payment.Debt = debt;
        debt.Payments.Add(payment);
        db.DebtPayments.Add(payment);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<DebtAdjustmentResultDto> AddAdjustmentAsync(
        Guid debtId,
        DebtAdjustmentRequest request,
        CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Account)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == debtId, cancellationToken)
            ?? throw AppException.NotFound("La deuda no existe.");
        if (debt.IsArchived)
        {
            throw AppException.BadRequest("DEBT_ARCHIVED", "La deuda está archivada.");
        }

        var date = request.Date ?? clock.Today;
        if (date > clock.Today)
        {
            throw AppException.BadRequest("INVALID_DATE", "La fecha del ajuste no puede ser futura.");
        }

        if (date < debt.BalanceDate)
        {
            throw AppException.BadRequest(
                "INVALID_DATE",
                "La fecha del ajuste no puede ser anterior a la fecha del saldo.");
        }

        if (request.NewCapital is null)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El capital real es obligatorio.");
        }

        var newCapital = Money.Normalize(request.NewCapital.Value);
        if (newCapital < 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El capital real no puede ser negativo.");
        }

        if (request.NewAccruedInterest is null)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El interés acumulado real es obligatorio.");
        }

        var newAccrued = Money.Normalize(request.NewAccruedInterest.Value);
        if (newAccrued < 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El interés acumulado real no puede ser negativo.");
        }

        var previous = DebtCalculator.CalculateLedger(
            debt.InitialBalance,
            debt.AnnualRate,
            debt.BalanceDate,
            debt.Payments,
            date,
            debt.Adjustments);
        if (previous.Capital == newCapital && previous.AccruedInterest == newAccrued)
        {
            throw AppException.Conflict(
                "NO_ADJUSTMENT_NEEDED",
                "El saldo ya coincide con el calculado a esa fecha.");
        }

        var adjustment = new DebtAdjustment
        {
            Id = Guid.NewGuid(),
            DebtId = debt.Id,
            Date = date,
            PreviousCapital = previous.Capital,
            PreviousAccruedInterest = previous.AccruedInterest,
            NewCapital = newCapital,
            NewAccruedInterest = newAccrued,
            Note = InputText.NormalizeNote(request.Note),
            CreatedAtUtc = clock.UtcNow
        };
        adjustment.Debt = debt;
        debt.Adjustments.Add(adjustment);
        db.DebtAdjustments.Add(adjustment);
        await db.SaveChangesAsync(cancellationToken);
        var mapped = Map(debt, clock.Today);
        return new DebtAdjustmentResultDto(
            mapped,
            mapped.Adjustments.FirstOrDefault(item => item.Id == adjustment.Id)
                ?? throw new InvalidOperationException("Adjustment was not mapped."));
    }

    public async Task<DebtDto> DeleteAdjustmentAsync(
        Guid debtId,
        Guid adjustmentId,
        CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Account)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == debtId, cancellationToken)
            ?? throw AppException.NotFound("La deuda no existe.");
        var adjustment = debt.Adjustments.FirstOrDefault(item => item.Id == adjustmentId)
            ?? throw AppException.NotFound("El ajuste no existe.");
        debt.Adjustments.Remove(adjustment);
        db.DebtAdjustments.Remove(adjustment);
        await db.SaveChangesAsync(cancellationToken);
        return Map(debt, clock.Today);
    }

    public async Task<ImportCardsResultDto> ImportCardsAsync(CancellationToken cancellationToken)
    {
        var accountList = await accounts.ListAsync(false, cancellationToken);
        var linkedAccountIds = await db.Debts.AsNoTracking()
            .Where(debt => debt.AccountId != null)
            .Select(debt => debt.AccountId!.Value)
            .ToListAsync(cancellationToken);
        var existingNames = await db.Debts.AsNoTracking()
            .Select(debt => debt.Name)
            .ToListAsync(cancellationToken);

        var now = clock.UtcNow;
        var today = clock.Today;
        var imported = 0;
        foreach (var card in accountList.Where(account => account.Type == "card" && (account.Debt ?? 0m) > 0m))
        {
            if (linkedAccountIds.Contains(card.Id))
            {
                continue;
            }

            if (existingNames.Any(name => string.Equals(name.Trim(), card.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            var debt = new Debt
            {
                Id = Guid.NewGuid(),
                Name = card.Name,
                Kind = DebtKind.Card,
                AnnualRate = null,
                InitialBalance = Money.Normalize(card.Debt ?? 0m),
                BalanceDate = today,
                MonthlyPayment = 0m,
                DueDay = card.DueDay ?? 1,
                AccountId = card.Id,
                CreatedAtUtc = now
            };
            db.Debts.Add(debt);
            existingNames.Add(card.Name);
            imported += 1;
        }

        if (imported > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        var debts = await ListAsync(false, cancellationToken);
        return new ImportCardsResultDto(imported, debts);
    }

    public async Task<DebtAnalysisDto> GetAnalysisAsync(decimal? extraMonthly, CancellationToken cancellationToken)
    {
        var extra = extraMonthly ?? 0m;
        if (extra < 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El pago extra no puede ser negativo.");
        }

        extra = Money.Normalize(extra);
        var today = clock.Today;
        var debts = await db.Debts.AsNoTracking()
            .Include(debt => debt.Account)
            .Include(debt => debt.Payments)
            .Include(debt => debt.Adjustments)
            .Where(debt => !debt.IsArchived && debt.Kind != DebtKind.Card)
            .ToListAsync(cancellationToken);
        var mapped = debts
            .Select(debt => Map(debt, today))
            .Where(debt => debt.TotalBalance > 0m)
            .OrderBy(debt => debt.TotalBalance)
            .ThenBy(debt => debt.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var inputs = mapped
            .Select(debt => new DebtSimulationInput(
                debt.Id,
                debt.Name,
                debt.CapitalBalance,
                debt.AccruedInterest,
                debt.AnnualRate,
                debt.MonthlyPayment,
                debt.DueDay))
            .ToList();
        var simulation = DebtCalculator.SimulateSnowball(inputs, extra, today);
        var baseline = DebtCalculator.SimulateSnowball(inputs, 0m, today);
        var items = mapped
            .Select((debt, index) => new DebtAnalysisItemDto(
                index + 1,
                debt.Id,
                debt.Name,
                debt.Kind,
                debt.AnnualRate,
                debt.CapitalBalance,
                debt.AccruedInterest,
                debt.TotalBalance,
                debt.MonthlyPayment,
                debt.DueDay,
                simulation.PayoffMonths.TryGetValue(debt.Id, out var month) ? month : null,
                simulation.PayoffDates.TryGetValue(debt.Id, out var date) ? date : null))
            .ToList();

        return new DebtAnalysisDto(
            today,
            extra,
            Money.Normalize(mapped.Sum(debt => debt.TotalBalance)),
            Money.Normalize(mapped.Sum(debt => debt.MonthlyPayment)),
            items,
            simulation.Projection,
            baseline.Projection);
    }

    private async Task<Debt> LoadForPaymentAsync(Guid id, CancellationToken cancellationToken)
    {
        var debt = await db.Debts
            .Include(item => item.Account)
            .Include(item => item.Payments)
            .Include(item => item.Adjustments)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La deuda no existe.");
        if (debt.IsArchived)
        {
            throw AppException.BadRequest("DEBT_ARCHIVED", "La deuda está archivada.");
        }

        return debt;
    }

    private (decimal Amount, DateOnly Date, string? Note) ValidatePayment(Debt debt, DebtPaymentRequest request)
    {
        var amount = Money.RequirePositive(request.Amount);
        var date = request.Date ?? clock.Today;
        if (date > clock.Today)
        {
            throw AppException.BadRequest("INVALID_DATE", "La fecha del pago no puede ser futura.");
        }

        if (date < debt.BalanceDate)
        {
            throw AppException.BadRequest(
                "INVALID_DATE",
                "La fecha del pago no puede ser anterior a la fecha del saldo.");
        }

        return (amount, date, InputText.NormalizeNote(request.Note));
    }

    private async Task<ValidatedDebt> ValidateAsync(
        SaveDebtRequest request,
        Debt? existing,
        CancellationToken cancellationToken)
    {
        var name = InputText.RequireName(request.Name);
        var kind = EnumText.ParseDebtKind(request.Kind);
        decimal? annualRate = null;
        if (request.AnnualRate is decimal rate)
        {
            if (rate < 0m || rate > 1000m)
            {
                throw AppException.BadRequest(
                    "INVALID_RATE",
                    "La tasa anual debe estar entre 0 y 1000.");
            }

            annualRate = Money.Normalize(rate);
        }

        var balance = Money.RequirePositive(request.Balance);
        var balanceDate = request.BalanceDate ?? clock.Today;
        if (balanceDate > clock.Today)
        {
            throw AppException.BadRequest("INVALID_DATE", "La fecha del saldo no puede ser futura.");
        }

        if (request.MonthlyPayment is null)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El pago mensual es obligatorio.");
        }

        var monthlyPayment = Money.Normalize(request.MonthlyPayment.Value);
        if (monthlyPayment < 0m)
        {
            throw AppException.BadRequest("INVALID_AMOUNT", "El pago mensual no puede ser negativo.");
        }

        var dueDay = request.DueDay ?? 0;
        if (dueDay < 1 || dueDay > 31)
        {
            throw AppException.BadRequest("INVALID_DUE_DAY", "El día de pago debe estar entre 1 y 31.");
        }

        Account? account = null;
        if (request.AccountId is Guid accountId && accountId != Guid.Empty)
        {
            account = await db.Accounts.FirstOrDefaultAsync(item => item.Id == accountId, cancellationToken)
                ?? throw AppException.BadRequest("ACCOUNT_NOT_FOUND", "La cuenta no existe.");
            if (account.Type != AccountType.Card)
            {
                throw AppException.BadRequest("INVALID_ACCOUNT", "La deuda solo puede vincularse a una tarjeta.");
            }

            if (account.IsArchived && account.Id != existing?.AccountId)
            {
                throw AppException.BadRequest("ACCOUNT_ARCHIVED", "La cuenta está archivada.");
            }
        }

        var names = await db.Debts.AsNoTracking()
            .Where(debt => !debt.IsArchived && (existing == null || debt.Id != existing.Id))
            .Select(debt => debt.Name)
            .ToListAsync(cancellationToken);
        if (names.Any(other => string.Equals(other.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            throw AppException.Conflict("DEBT_NAME_TAKEN", "Ya existe una deuda con ese nombre.");
        }

        if (existing is not null && existing.Payments.Count > 0 && balanceDate > existing.Payments.Min(payment => payment.Date))
        {
            throw AppException.BadRequest(
                "INVALID_BALANCE_DATE",
                "La fecha del saldo no puede ser posterior a los pagos registrados.");
        }

        return new ValidatedDebt(
            name,
            kind,
            annualRate,
            balance,
            balanceDate,
            monthlyPayment,
            dueDay,
            account);
    }

    private static DebtDto Map(Debt debt, DateOnly asOfDate)
    {
        var ledger = DebtCalculator.CalculateLedger(
            debt.InitialBalance,
            debt.AnnualRate,
            debt.BalanceDate,
            debt.Payments,
            asOfDate,
            debt.Adjustments);
        var entries = ledger.Entries.ToDictionary(entry => entry.PaymentId);
        var payments = debt.Payments
            .OrderBy(payment => payment.Date)
            .ThenBy(payment => payment.CreatedAtUtc)
            .ThenBy(payment => payment.Id)
            .Select(payment => MapPayment(payment, entries.GetValueOrDefault(payment.Id)))
            .ToList();
        var adjustments = debt.Adjustments
            .OrderBy(adjustment => adjustment.Date)
            .ThenBy(adjustment => adjustment.CreatedAtUtc)
            .ThenBy(adjustment => adjustment.Id)
            .Select(adjustment => new DebtAdjustmentDto(
                adjustment.Id,
                adjustment.Date,
                adjustment.PreviousCapital,
                adjustment.PreviousAccruedInterest,
                adjustment.NewCapital,
                adjustment.NewAccruedInterest,
                adjustment.Note,
                adjustment.CreatedAtUtc))
            .ToList();
        return new DebtDto(
            debt.Id,
            debt.Name,
            EnumText.ToApi(debt.Kind),
            debt.AnnualRate,
            debt.InitialBalance,
            debt.BalanceDate,
            debt.MonthlyPayment,
            debt.DueDay,
            debt.AccountId,
            debt.Account?.Name,
            debt.IsArchived,
            ledger.Capital,
            ledger.AccruedInterest,
            ledger.TotalBalance,
            payments,
            adjustments);
    }

    private static DebtPaymentDto MapPayment(DebtPayment payment, DebtLedgerEntry? entry) => new(
        payment.Id,
        payment.MovementId,
        payment.Amount,
        payment.Date,
        payment.Note,
        entry?.InterestApplied ?? 0m,
        entry?.CapitalApplied ?? 0m,
        entry?.Unapplied ?? 0m,
        entry?.CapitalAfter ?? 0m,
        entry?.InterestAfter ?? 0m,
        payment.CreatedAtUtc);

    private sealed record ValidatedDebt(
        string Name,
        DebtKind Kind,
        decimal? AnnualRate,
        decimal Balance,
        DateOnly BalanceDate,
        decimal MonthlyPayment,
        int DueDay,
        Account? Account);
}
