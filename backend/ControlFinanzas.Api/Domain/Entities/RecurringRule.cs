namespace ControlFinanzas.Api.Domain.Entities;

public enum RecurringRuleKind
{
    Expense,
    Debt
}

public sealed class RecurringRule
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public RecurringRuleKind Kind { get; set; }
    public decimal Amount { get; set; }
    public Guid CategoryId { get; set; }
    public Guid? AccountId { get; set; }

    /// <summary>Comma-separated day numbers (1-31). Mutually exclusive with WeekdaysCsv.</summary>
    public string? DaysCsv { get; set; }

    /// <summary>Comma-separated ISO weekdays (1=Monday .. 7=Sunday). Mutually exclusive with DaysCsv.</summary>
    public string? WeekdaysCsv { get; set; }

    /// <summary>Optional JSON array of per-day gross/discount entries for days-of-month rules.</summary>
    public string? DayAmountsJson { get; set; }

    public Guid? DebtId { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public Category Category { get; set; } = null!;
    public Account? Account { get; set; }
    public Debt? Debt { get; set; }
}
