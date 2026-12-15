namespace ControlFinanzas.Api.Domain.Entities;

public sealed class Budget
{
    public Guid Id { get; set; }
    public DateOnly PeriodMonth { get; set; }
    public Guid CategoryId { get; set; }
    public decimal Amount { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public Category Category { get; set; } = null!;
}
