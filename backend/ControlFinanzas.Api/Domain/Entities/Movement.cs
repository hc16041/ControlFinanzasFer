namespace ControlFinanzas.Api.Domain.Entities;

/// <summary>Single ledger entry. Table name is "transactions".</summary>
public sealed class Movement
{
    public Guid Id { get; set; }
    public TransactionType Type { get; set; }
    public DateOnly Date { get; set; }
    public decimal Amount { get; set; }
    public Guid? FromAccountId { get; set; }
    public Guid? ToAccountId { get; set; }
    public Guid? CategoryId { get; set; }
    public Guid? RecurringRuleId { get; set; }
    public DateOnly? OccurrenceDate { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public Account? FromAccount { get; set; }
    public Account? ToAccount { get; set; }
    public Category? Category { get; set; }
    public RecurringRule? RecurringRule { get; set; }
}
