namespace ControlFinanzas.Api.Application.Debts;

public sealed record DebtPaymentDto(
    Guid Id,
    Guid? MovementId,
    decimal Amount,
    DateOnly Date,
    string? Note,
    decimal InterestApplied,
    decimal CapitalApplied,
    decimal Unapplied,
    decimal CapitalAfter,
    decimal InterestAfter,
    DateTimeOffset CreatedAt);

public sealed record DebtAdjustmentDto(
    Guid Id,
    DateOnly Date,
    decimal PreviousCapital,
    decimal PreviousAccruedInterest,
    decimal NewCapital,
    decimal NewAccruedInterest,
    string? Note,
    DateTimeOffset CreatedAt);

public sealed record DebtAdjustmentRequest(
    DateOnly? Date,
    decimal? NewCapital,
    decimal? NewAccruedInterest,
    string? Note);

public sealed record DebtAdjustmentResultDto(
    DebtDto Debt,
    DebtAdjustmentDto Adjustment);

public sealed record DebtDto(
    Guid Id,
    string Name,
    string Kind,
    decimal? AnnualRate,
    decimal Balance,
    DateOnly BalanceDate,
    decimal MonthlyPayment,
    int DueDay,
    Guid? AccountId,
    string? AccountName,
    bool IsArchived,
    decimal CapitalBalance,
    decimal AccruedInterest,
    decimal TotalBalance,
    IReadOnlyList<DebtPaymentDto> Payments,
    IReadOnlyList<DebtAdjustmentDto> Adjustments);

public sealed record SaveDebtRequest(
    string? Name,
    string? Kind,
    decimal? AnnualRate,
    decimal? Balance,
    DateOnly? BalanceDate,
    decimal? MonthlyPayment,
    int? DueDay,
    Guid? AccountId);

public sealed record DebtPaymentRequest(
    decimal? Amount,
    DateOnly? Date,
    string? Note);

public sealed record DebtPaymentResultDto(
    DebtDto Debt,
    DebtPaymentDto Payment);

public sealed record DebtAnalysisItemDto(
    int Rank,
    Guid Id,
    string Name,
    string Kind,
    decimal? AnnualRate,
    decimal CapitalBalance,
    decimal AccruedInterest,
    decimal TotalBalance,
    decimal MonthlyPayment,
    int DueDay,
    int? PayoffMonth,
    DateOnly? PayoffDate);

public sealed record DebtProjectionDto(
    int Months,
    DateOnly? PayoffDate,
    decimal TotalInterest,
    decimal TotalPaid,
    bool NonAmortizing);

public sealed record DebtAnalysisDto(
    DateOnly AsOfDate,
    decimal ExtraMonthly,
    decimal TotalBalance,
    decimal TotalMonthlyPayment,
    IReadOnlyList<DebtAnalysisItemDto> Snowball,
    DebtProjectionDto Projection,
    DebtProjectionDto Baseline);

public sealed record ImportCardsResultDto(
    int Imported,
    IReadOnlyList<DebtDto> Debts);
