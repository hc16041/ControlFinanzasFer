using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Application.Debts;

public sealed record DebtLedgerEntry(
    Guid PaymentId,
    DateOnly Date,
    decimal Amount,
    decimal InterestApplied,
    decimal CapitalApplied,
    decimal Unapplied,
    decimal CapitalAfter,
    decimal InterestAfter);

public sealed record DebtLedgerState(
    decimal Capital,
    decimal AccruedInterest,
    decimal TotalBalance,
    IReadOnlyList<DebtLedgerEntry> Entries);

public sealed record DebtSimulationInput(
    Guid Id,
    string Name,
    decimal Capital,
    decimal AccruedInterest,
    decimal? AnnualRate,
    decimal MonthlyPayment,
    int DueDay);

public sealed record DebtSimulationResult(
    DebtProjectionDto Projection,
    IReadOnlyDictionary<Guid, int> PayoffMonths,
    IReadOnlyDictionary<Guid, DateOnly> PayoffDates);

public static class DebtCalculator
{
    /// <summary>
    /// Simple interest on daily capital balance using the calendar year (365/366) and actual elapsed days.
    /// Interest is never capitalized and fees/charges are not part of the interest base.
    /// </summary>
    public static decimal AccrueInterest(
        decimal capital,
        decimal? annualRatePercent,
        DateOnly fromDate,
        DateOnly toDate)
    {
        if (capital <= 0m || annualRatePercent is null or <= 0m || toDate <= fromDate)
        {
            return 0m;
        }

        var rate = annualRatePercent.Value / 100m;
        var total = 0m;
        var cursor = fromDate;
        while (cursor < toDate)
        {
            var nextYear = new DateOnly(cursor.Year + 1, 1, 1);
            var segmentEnd = toDate < nextYear ? toDate : nextYear;
            var days = segmentEnd.DayNumber - cursor.DayNumber;
            var yearDays = DateTime.IsLeapYear(cursor.Year) ? 366m : 365m;
            total += capital * rate / yearDays * days;
            cursor = segmentEnd;
        }

        return Money.Normalize(total);
    }

    public static DebtLedgerState CalculateLedger(
        decimal initialCapital,
        decimal? annualRatePercent,
        DateOnly balanceDate,
        IEnumerable<DebtPayment> payments,
        DateOnly asOfDate,
        IEnumerable<DebtAdjustment>? adjustments = null)
    {
        var capital = Money.Normalize(initialCapital);
        var accrued = 0m;
        var lastDate = balanceDate;
        var entries = new List<DebtLedgerEntry>();

        var events = new List<LedgerEvent>();
        foreach (var payment in payments.Where(payment => payment.Date <= asOfDate))
        {
            events.Add(new LedgerEvent(payment.Date, payment.CreatedAtUtc, payment.Id, payment, null));
        }

        foreach (var adjustment in (adjustments ?? []).Where(adjustment => adjustment.Date <= asOfDate))
        {
            events.Add(new LedgerEvent(adjustment.Date, adjustment.CreatedAtUtc, adjustment.Id, null, adjustment));
        }

        var ordered = events
            .OrderBy(item => item.Date)
            .ThenBy(item => item.CreatedAtUtc)
            .ThenBy(item => item.Id)
            .ToList();

        foreach (var item in ordered)
        {
            if (item.Date > lastDate)
            {
                accrued = Money.Normalize(accrued + AccrueInterest(capital, annualRatePercent, lastDate, item.Date));
                lastDate = item.Date;
            }

            if (item.Adjustment is not null)
            {
                capital = Money.Normalize(item.Adjustment.NewCapital);
                accrued = Money.Normalize(item.Adjustment.NewAccruedInterest);
                lastDate = item.Date;
                continue;
            }

            var payment = item.Payment!;
            var amount = Money.Normalize(payment.Amount);
            var toInterest = Math.Min(amount, accrued);
            accrued = Money.Normalize(accrued - toInterest);
            var remaining = Money.Normalize(amount - toInterest);
            var toCapital = Math.Min(remaining, capital);
            capital = Money.Normalize(capital - toCapital);
            var unapplied = Money.Normalize(remaining - toCapital);

            entries.Add(new DebtLedgerEntry(
                payment.Id,
                payment.Date,
                amount,
                Money.Normalize(toInterest),
                Money.Normalize(toCapital),
                unapplied,
                capital,
                accrued));
        }

        if (asOfDate > lastDate && capital > 0m)
        {
            accrued = Money.Normalize(accrued + AccrueInterest(capital, annualRatePercent, lastDate, asOfDate));
        }

        return new DebtLedgerState(
            capital,
            accrued,
            Money.Normalize(capital + accrued),
            entries);
    }

    private sealed record LedgerEvent(
        DateOnly Date,
        DateTimeOffset CreatedAtUtc,
        Guid Id,
        DebtPayment? Payment,
        DebtAdjustment? Adjustment);

    public static DebtSimulationResult SimulateSnowball(
        IReadOnlyList<DebtSimulationInput> debtsInSnowballOrder,
        decimal extraMonthly,
        DateOnly asOfDate,
        int maxMonths = 600)
    {
        var debts = debtsInSnowballOrder
            .Select(item => new SimulationDebt(
                item.Id,
                item.Name,
                Money.Normalize(item.Capital),
                Money.Normalize(item.AccruedInterest),
                item.AnnualRate,
                Money.Normalize(item.MonthlyPayment),
                item.DueDay,
                asOfDate))
            .ToList();

        var payoffMonths = new Dictionary<Guid, int>();
        var payoffDates = new Dictionary<Guid, DateOnly>();
        if (debts.Count == 0 || debts.All(item => item.Total <= 0m))
        {
            foreach (var debt in debts)
            {
                payoffMonths[debt.Id] = 0;
                payoffDates[debt.Id] = asOfDate;
            }

            return new DebtSimulationResult(
                new DebtProjectionDto(0, asOfDate, 0m, 0m, false),
                payoffMonths,
                payoffDates);
        }

        foreach (var debt in debts.Where(item => item.Total <= 0m))
        {
            payoffMonths[debt.Id] = 0;
            payoffDates[debt.Id] = asOfDate;
        }

        var targetIndex = debts.FindIndex(item => item.Total > 0m);
        var freedMonthly = 0m;
        var freedDebtIds = new HashSet<Guid>();
        var hadPositiveBalance = debts.Where(item => item.Total > 0m).Select(item => item.Id).ToHashSet();
        var totalInterest = 0m;
        var totalPaid = 0m;
        var lastPaymentDate = asOfDate;
        var hadPayment = false;
        var monthOffset = 0;

        while (monthOffset < maxMonths && debts.Any(item => item.Total > 0m))
        {
            monthOffset += 1;
            var monthStart = new DateOnly(asOfDate.Year, asOfDate.Month, 1).AddMonths(monthOffset - 1);

            for (var index = 0; index < debts.Count; index += 1)
            {
                var debt = debts[index];
                if (debt.Total <= 0m)
                {
                    continue;
                }

                var dueDate = new DateOnly(
                    monthStart.Year,
                    monthStart.Month,
                    Math.Min(debt.DueDay, DateTime.DaysInMonth(monthStart.Year, monthStart.Month)));
                if (dueDate <= debt.LastDate || dueDate < asOfDate)
                {
                    continue;
                }

                var accrued = Money.Normalize(
                    debt.Accrued + AccrueInterest(debt.Capital, debt.AnnualRate, debt.LastDate, dueDate));
                debt.LastDate = dueDate;
                debt.Accrued = accrued;

                var payment = debt.MonthlyPayment + (index == targetIndex ? extraMonthly + freedMonthly : 0m);
                payment = Money.Normalize(payment);
                if (payment <= 0m)
                {
                    continue;
                }

                var toInterest = Math.Min(payment, debt.Accrued);
                debt.Accrued = Money.Normalize(debt.Accrued - toInterest);
                var remaining = Money.Normalize(payment - toInterest);
                var toCapital = Math.Min(remaining, debt.Capital);
                debt.Capital = Money.Normalize(debt.Capital - toCapital);

                var applied = Money.Normalize(toInterest + toCapital);
                totalInterest = Money.Normalize(totalInterest + toInterest);
                totalPaid = Money.Normalize(totalPaid + applied);
                lastPaymentDate = dueDate;
                hadPayment = true;

                if (debt.Total <= 0m && !payoffMonths.ContainsKey(debt.Id))
                {
                    payoffMonths[debt.Id] = Math.Max(1, MonthDiff(asOfDate, dueDate));
                    payoffDates[debt.Id] = dueDate;
                }
            }

            foreach (var debt in debts.Where(item => item.Total <= 0m && hadPositiveBalance.Contains(item.Id)))
            {
                if (freedDebtIds.Add(debt.Id))
                {
                    freedMonthly = Money.Normalize(freedMonthly + debt.MonthlyPayment);
                }
            }

            while (targetIndex < debts.Count && debts[targetIndex].Total <= 0m)
            {
                targetIndex += 1;
            }
        }

        var allPaid = debts.All(item => item.Total <= 0m);
        if (allPaid)
        {
            foreach (var debt in debts)
            {
                if (!payoffMonths.ContainsKey(debt.Id))
                {
                    payoffMonths[debt.Id] = hadPayment ? Math.Max(1, MonthDiff(asOfDate, lastPaymentDate)) : 0;
                    payoffDates[debt.Id] = hadPayment ? lastPaymentDate : asOfDate;
                }
            }

            var months = hadPayment ? Math.Max(1, MonthDiff(asOfDate, lastPaymentDate)) : 0;
            return new DebtSimulationResult(
                new DebtProjectionDto(months, hadPayment ? lastPaymentDate : asOfDate, totalInterest, totalPaid, false),
                payoffMonths,
                payoffDates);
        }

        return new DebtSimulationResult(
            new DebtProjectionDto(maxMonths, null, totalInterest, totalPaid, true),
            payoffMonths,
            payoffDates);
    }

    private static int MonthDiff(DateOnly fromDate, DateOnly toDate) =>
        (toDate.Year - fromDate.Year) * 12 + (toDate.Month - fromDate.Month);

    private sealed class SimulationDebt(
        Guid id,
        string name,
        decimal capital,
        decimal accrued,
        decimal? annualRate,
        decimal monthlyPayment,
        int dueDay,
        DateOnly lastDate)
    {
        public Guid Id { get; } = id;
        public string Name { get; } = name;
        public decimal Capital { get; set; } = capital;
        public decimal Accrued { get; set; } = accrued;
        public decimal? AnnualRate { get; } = annualRate;
        public decimal MonthlyPayment { get; } = monthlyPayment;
        public int DueDay { get; } = dueDay;
        public DateOnly LastDate { get; set; } = lastDate;
        public decimal Total => Money.Normalize(Capital + Accrued);
    }
}
