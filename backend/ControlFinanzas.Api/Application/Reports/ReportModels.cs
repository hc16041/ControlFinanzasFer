namespace ControlFinanzas.Api.Application.Reports;

public sealed record CategorySpendingDto(
    Guid CategoryId,
    string CategoryName,
    decimal Amount,
    decimal PreviousAmount,
    decimal Variation);

public sealed record SummaryReportDto(
    string Month,
    decimal TotalExpenses,
    decimal TotalIncome,
    decimal Net,
    decimal TotalPreviousExpenses,
    IReadOnlyList<CategorySpendingDto> Categories);

public sealed record EvolutionItemDto(string Month, decimal Expenses, decimal Income, decimal Net);

public sealed record EvolutionReportDto(IReadOnlyList<EvolutionItemDto> Items);

public sealed record CardReportItemDto(
    Guid AccountId,
    string Name,
    decimal Debt,
    decimal? CreditLimit,
    decimal? AvailableCredit,
    decimal Charges,
    decimal Payments);

public sealed record CardsReportDto(
    string Month,
    IReadOnlyList<CardReportItemDto> Items,
    decimal TotalDebt,
    decimal TotalCreditLimit,
    decimal TotalAvailableCredit,
    decimal TotalCharges,
    decimal TotalPayments);
