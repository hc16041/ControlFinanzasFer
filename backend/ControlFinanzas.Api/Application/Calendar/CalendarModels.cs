using System.Text.Json.Serialization;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Application.Calendar;

public sealed record RuleDayAmount(int Day, decimal GrossAmount, decimal Discount)
{
    [JsonIgnore]
    public decimal Total => Money.Normalize(GrossAmount - Discount);
}

public sealed record RecurringRuleDayAmountDto(
    int Day,
    decimal GrossAmount,
    decimal Discount,
    decimal Total);

public sealed record RecurringRuleDayAmountRequest(
    int Day,
    decimal? GrossAmount,
    decimal? Discount);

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
    bool IsArchived,
    IReadOnlyList<RecurringRuleDayAmountDto> DayAmounts,
    Guid? DebtId,
    string? DebtName);

public sealed record RecurringRuleRequest(
    string? Name,
    string? Kind,
    decimal? Amount,
    Guid? CategoryId,
    Guid? AccountId,
    int[]? Days,
    int[]? Weekdays,
    RecurringRuleDayAmountRequest[]? DayAmounts,
    Guid? DebtId);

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
    string? Note,
    Guid? GoalId);

public sealed record PayCalendarResultDto(TransactionDto Movement);
