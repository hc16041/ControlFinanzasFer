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
    Guid? FromAccountId,
    string? Note);

public sealed record SavingsWithdrawalRequest(
    decimal? Amount,
    DateOnly? Date,
    Guid? ToAccountId,
    string? Note);
