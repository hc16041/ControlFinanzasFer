namespace ControlFinanzas.Api.Application.Budgets;

public sealed record BudgetItemDto(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    decimal Spent,
    decimal Remaining);

public sealed record BudgetListDto(
    string Month,
    IReadOnlyList<BudgetItemDto> Items,
    decimal TotalBudgeted,
    decimal TotalSpent,
    decimal TotalRemaining);

public sealed record SaveBudgetRequest(string? Month, Guid? CategoryId, decimal? Amount);

public sealed record CopyPreviousBudgetRequest(string? Month);

public sealed record CopyBudgetResultDto(int Copied);
