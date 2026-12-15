namespace ControlFinanzas.Api.Domain.Entities;

public enum SavingsGoalMovementType
{
    Contribution,
    Withdrawal
}

public sealed class SavingsGoal
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public decimal TargetAmount { get; set; }
    public DateOnly? TargetDate { get; set; }
    public bool IsArchived { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset? UpdatedAtUtc { get; set; }

    public ICollection<SavingsGoalMovement> Movements { get; set; } = new List<SavingsGoalMovement>();
}

public sealed class SavingsGoalMovement
{
    public Guid Id { get; set; }
    public Guid GoalId { get; set; }
    public Guid? MovementId { get; set; }
    public SavingsGoalMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public DateOnly Date { get; set; }
    public string? Note { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }

    public SavingsGoal Goal { get; set; } = null!;
}
