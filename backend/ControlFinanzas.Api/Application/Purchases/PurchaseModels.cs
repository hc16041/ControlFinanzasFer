namespace ControlFinanzas.Api.Application.Purchases;

public sealed record PurchaseDto(
    Guid Id,
    string CardId,
    string CardName,
    string Category,
    decimal Amount,
    decimal ReturnRate,
    decimal Savings,
    decimal CapAmount,
    bool CountsTowardCap,
    DateOnly Date,
    string? Note,
    DateTimeOffset CreatedAt);

public sealed record RegisterPurchaseRequest(
    string? CardId,
    string? Category,
    decimal? Amount,
    decimal? ReturnRate,
    decimal? Savings,
    bool? CountsTowardCap,
    DateOnly? Date,
    string? Note);

public sealed record CardCapDto(
    string CardId,
    string Name,
    decimal Accumulated,
    decimal Limit,
    decimal Remaining,
    bool Topped);

public sealed record PurchaseListDto(
    string Month,
    IReadOnlyList<PurchaseDto> Purchases,
    IReadOnlyList<CardCapDto> Caps);

public sealed record ResetMonthRequest(string? Month);

public sealed record ResetMonthResultDto(int Deleted);
