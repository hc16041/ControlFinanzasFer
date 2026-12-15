namespace ControlFinanzas.Api.Application.Goals;

public sealed record SavingsGoalMovementDto(
    Guid Id,
    string Type,
    decimal Amount,
    DateOnly Date,
    string? Note);

public sealed record SavingsGoalDto(
    Guid Id,
    string Name,
    decimal TargetAmount,
    DateOnly? TargetDate,
    decimal SavedAmount,
    decimal Remaining,
    decimal Progress,
    bool IsArchived,
    IReadOnlyList<SavingsGoalMovementDto> Movements);

public sealed record SaveSavingsGoalRequest(string? Name, decimal? TargetAmount, DateOnly? TargetDate);

public sealed record SavingsGoalAmountRequest(decimal? Amount, DateOnly? Date, string? Note);
