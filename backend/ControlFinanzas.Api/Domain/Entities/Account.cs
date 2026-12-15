namespace ControlFinanzas.Api.Domain.Entities;

public sealed class Account
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; }

    /// <summary>Signed opening balance: positive for cash/bank/savings savings, negative for card debt.</summary>
    public decimal OpeningBalance { get; set; }

    public decimal? CreditLimit { get; set; }
    public int? CutoffDay { get; set; }
    public int? DueDay { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}
