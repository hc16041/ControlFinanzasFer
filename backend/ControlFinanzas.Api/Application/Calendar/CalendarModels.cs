using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Application.Calendar;

public sealed record RecurringRuleDto(
    Guid Id,
    string Name,
    string Kind,
    decimal Amount,
    Guid CategoryId,
    string CategoryName,
    Guid? AccountId,
    string? AccountName,
    int[] Days,
    int[] Weekdays,
    bool IsArchived);

public sealed record RecurringRuleRequest(
    string? Name,
    string? Kind,
    decimal? Amount,
    Guid? CategoryId,
    Guid? AccountId,
    int[]? Days,
    int[]? Weekdays);

public sealed record CalendarEventDto(
    DateOnly Date,
    string Type,
    string Name,
    decimal? Amount,
    string Detail,
    Guid? RecurringRuleId,
    Guid? CategoryId,
    Guid? DefaultAccountId,
    Guid? CardAccountId,
    bool Paid,
    Guid? PaidTransactionId);

public sealed record CalendarDto(
    IReadOnlyList<CalendarEventDto> Events,
    decimal FixedTotal,
    decimal DebtTotal,
    decimal MonthlyCommitment);

public sealed record PayCalendarRequest(
    Guid? RecurringRuleId,
    DateOnly? OccurrenceDate,
    decimal? Amount,
    Guid? FromAccountId,
    string? Note);

public sealed record PayCalendarResultDto(TransactionDto Movement);
