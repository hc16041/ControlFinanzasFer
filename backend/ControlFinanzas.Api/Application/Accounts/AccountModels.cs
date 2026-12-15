using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Application.Accounts;

public sealed record AccountDto(
    Guid Id,
    string Name,
    string Type,
    decimal Balance,
    decimal? CreditLimit,
    int? CutoffDay,
    int? DueDay,
    bool IsArchived,
    decimal? Debt,
    decimal? AvailableCredit,
    DateOnly? NextCutoffDate,
    DateOnly? NextDueDate);

public sealed record CreateAccountRequest(
    string? Name,
    string? Type,
    decimal? InitialAmount,
    decimal? CreditLimit,
    int? CutoffDay,
    int? DueDay);

public sealed record UpdateAccountRequest(
    string? Name,
    decimal? CreditLimit,
    int? CutoffDay,
    int? DueDay);

public sealed record AdjustAccountRequest(
    decimal? ActualBalance,
    DateOnly? Date,
    string? Note);

public sealed record AdjustAccountResultDto(
    TransactionDto Movement,
    AccountDto Account);
