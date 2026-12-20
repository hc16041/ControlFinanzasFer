namespace ControlFinanzas.Api.Domain.Entities;

public sealed class CardPurchase
{
    public Guid Id { get; set; }
    public string CardId { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public decimal ReturnRate { get; set; }
    public decimal Savings { get; set; }
    public decimal CapAmount { get; set; }
    public bool CountsTowardCap { get; set; }
    public DateOnly Date { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
