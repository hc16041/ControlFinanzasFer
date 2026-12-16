using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Application.Common;

public static class EnumText
{
    public static string ToApi(AccountType value) => value switch
    {
        AccountType.Cash => "cash",
        AccountType.Bank => "bank",
        AccountType.Card => "card",
        AccountType.Savings => "savings",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static string ToApi(CategoryKind value) => value switch
    {
        CategoryKind.Expense => "expense",
        CategoryKind.Income => "income",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static string ToApi(RecurringRuleKind value) => value switch
    {
        RecurringRuleKind.Expense => "expense",
        RecurringRuleKind.Debt => "debt",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static string ToApi(SavingsGoalMovementType value) => value switch
    {
        SavingsGoalMovementType.Contribution => "contribution",
        SavingsGoalMovementType.Withdrawal => "withdrawal",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static string ToApi(DebtKind value) => value switch
    {
        DebtKind.Normal => "normal",
        DebtKind.Card => "card",
        DebtKind.ExtraFinanciamiento => "extrafinanciamiento",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static DebtKind ParseDebtKind(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "normal" => DebtKind.Normal,
        "card" => DebtKind.Card,
        "extrafinanciamiento" => DebtKind.ExtraFinanciamiento,
        _ => throw AppException.BadRequest("INVALID_DEBT_KIND", "Tipo de deuda inválido.")
    };

    public static string ToApi(TransactionType value) => value switch
    {
        TransactionType.Expense => "expense",
        TransactionType.Income => "income",
        TransactionType.Transfer => "transfer",
        TransactionType.Adjustment => "adjustment",
        TransactionType.Savings => "savings",
        _ => throw new ArgumentOutOfRangeException(nameof(value), value, null)
    };

    public static AccountType ParseAccountType(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "cash" => AccountType.Cash,
        "bank" => AccountType.Bank,
        "card" => AccountType.Card,
        "savings" => AccountType.Savings,
        _ => throw AppException.BadRequest("INVALID_ACCOUNT_TYPE", "Tipo de cuenta inválido.")
    };

    public static CategoryKind ParseCategoryKind(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "expense" => CategoryKind.Expense,
        "income" => CategoryKind.Income,
        _ => throw AppException.BadRequest("INVALID_CATEGORY_KIND", "Tipo de categoría inválido.")
    };

    public static RecurringRuleKind ParseRecurringRuleKind(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "expense" => RecurringRuleKind.Expense,
        "debt" => RecurringRuleKind.Debt,
        _ => throw AppException.BadRequest("INVALID_RULE_KIND", "Tipo de regla inválido.")
    };

    public static TransactionType ParseTransactionType(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "expense" => TransactionType.Expense,
        "income" => TransactionType.Income,
        "transfer" => TransactionType.Transfer,
        "adjustment" => TransactionType.Adjustment,
        "savings" => TransactionType.Savings,
        _ => throw AppException.BadRequest("INVALID_TYPE", "Tipo de movimiento inválido.")
    };
}
