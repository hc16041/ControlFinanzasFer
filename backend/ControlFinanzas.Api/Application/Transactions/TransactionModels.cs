using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Application.Transactions;

public sealed record TransactionDto(
    Guid Id,
    string Type,
    decimal Amount,
    DateOnly Date,
    Guid? FromAccountId,
    string? FromAccountName,
    Guid? ToAccountId,
    string? ToAccountName,
    Guid? CategoryId,
    string? CategoryName,
    string? Note,
    Guid? RecurringRuleId,
    DateOnly? OccurrenceDate,
    DateTimeOffset CreatedAt);

public sealed record TransactionRequest(
    string? Type,
    decimal? Amount,
    DateOnly? Date,
    Guid? FromAccountId,
    Guid? ToAccountId,
    Guid? CategoryId,
    string? Note);

public sealed record TransactionListDto(
    IReadOnlyList<TransactionDto> Items,
    decimal TotalExpenses,
    decimal TotalIncome);

public static class TransactionMapper
{
    public static TransactionDto Map(Movement movement) => new(
        movement.Id,
        EnumText.ToApi(movement.Type),
        movement.Amount,
        movement.Date,
        movement.FromAccountId,
        movement.FromAccount?.Name,
        movement.ToAccountId,
        movement.ToAccount?.Name,
        movement.CategoryId,
        movement.Category?.Name,
        movement.Note,
        movement.RecurringRuleId,
        movement.OccurrenceDate,
        movement.CreatedAtUtc);
}
