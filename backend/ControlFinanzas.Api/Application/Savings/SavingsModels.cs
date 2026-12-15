using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Application.Savings;

public sealed record SavingsDto(
    AccountDto Account,
    decimal Balance,
    IReadOnlyList<TransactionDto> Movements);

public sealed record SavingsEntryRequest(
    decimal? Amount,
    DateOnly? Date,
    string? Note,
    Guid? GoalId);

public sealed record SavingsWithdrawalRequest(
    decimal? Amount,
    DateOnly? Date,
    string? Note,
    Guid? GoalId);
