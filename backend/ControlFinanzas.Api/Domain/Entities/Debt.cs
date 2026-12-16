namespace ControlFinanzas.Api.Domain.Entities;

public enum DebtKind
{
    Normal,
    Card,
    ExtraFinanciamiento
}

public sealed class Debt
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DebtKind Kind { get; set; }

    /// <summary>Annual nominal interest rate in percent (e.g. 36.50 for 36.5%). Null means pending configuration.</summary>
    public decimal? AnnualRate { get; set; }

    /// <summary>Capital owed as of BalanceDate.</summary>
    public decimal InitialBalance { get; set; }

    public DateOnly BalanceDate { get; set; }
    public decimal MonthlyPayment { get; set; }
    public int DueDay { get; set; }
    public Guid? AccountId { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public Account? Account { get; set; }
    public List<DebtPayment> Payments { get; set; } = [];
    public List<DebtAdjustment> Adjustments { get; set; } = [];
}

public sealed class DebtPayment
{
    public Guid Id { get; set; }
    public Guid DebtId { get; set; }
    public Guid? MovementId { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public Debt Debt { get; set; } = null!;
    public Movement? Movement { get; set; }
}

public sealed class DebtAdjustment
{
    public Guid Id { get; set; }
    public Guid DebtId { get; set; }
    public DateOnly Date { get; set; }
    public decimal PreviousCapital { get; set; }
    public decimal PreviousAccruedInterest { get; set; }
    public decimal NewCapital { get; set; }
    public decimal NewAccruedInterest { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    public Debt Debt { get; set; } = null!;
}
