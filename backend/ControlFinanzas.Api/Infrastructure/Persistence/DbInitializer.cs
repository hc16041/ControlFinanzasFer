using ControlFinanzas.Api.Application.Calendar;
using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Infrastructure.Persistence;

public sealed class DbInitializer(
    AppDbContext db,
    IConfiguration configuration,
    IClock clock,
    ILogger<DbInitializer> logger)
{
    private static readonly string[] ExpenseCategories =
    [
        "Alimentación", "Transporte", "Servicios", "Hogar", "Salud", "Ocio", "Deudas", "Ahorro", "Otros"
    ];

    private static readonly string[] IncomeCategories =
    [
        "Salario", "Negocio", "Otros ingresos"
    ];

    private static readonly (string Name, int CutoffDay, int DueDay)[] CalendarCards =
    [
        ("EMMA Credicomer", 20, 16),
        ("BAC", 3, 25),
        ("UNO", 19, 13),
        ("Niu", 22, 16),
        ("Agrícola Gold", 9, 3),
        ("Agrícola Platinum", 9, 3),
        ("One", 11, 6)
    ];

    private static readonly (string Name, RecurringRuleKind Kind, decimal Amount, int[]? Days, int[]? Weekdays, string CategoryName, RuleDayAmount[]? DayAmounts)[] DefaultRules =
    [
        ("Gasolina", RecurringRuleKind.Expense, 98.90m, [9, 20, 25], null, "Transporte",
            [
                new RuleDayAmount(9, 35m, 2.10m),
                new RuleDayAmount(20, 40m, 4m),
                new RuleDayAmount(25, 40m, 10m)
            ]),
        ("Comida", RecurringRuleKind.Expense, 50m, null, [2, 4], "Alimentación", null),
        ("Aporte Madre", RecurringRuleKind.Expense, 200m, [15, 30], null, "Otros", null),
        ("Mantenimiento Vehículo", RecurringRuleKind.Expense, 50m, [15], null, "Transporte", null),
        ("Ahorro Empresarial", RecurringRuleKind.Expense, 50m, [30], null, "Ahorro", null),
        ("Internet", RecurringRuleKind.Expense, 33m, [24], null, "Servicios", null),
        ("Luz", RecurringRuleKind.Expense, 35m, [5], null, "Servicios", null),
        ("Internet móvil", RecurringRuleKind.Expense, 13m, [13], null, "Servicios", null),
        ("Gimnasio", RecurringRuleKind.Expense, 30m, [8], null, "Servicios", null),
        ("Spotify", RecurringRuleKind.Expense, 4m, [14], null, "Servicios", null),
        ("opencode", RecurringRuleKind.Expense, 10m, [25], null, "Servicios", null),
        ("Banco Agrícola", RecurringRuleKind.Debt, 240m, [30], null, "Deudas", null),
        ("BAC Préstamo", RecurringRuleKind.Debt, 171m, [3], null, "Deudas", null),
        ("BAC Extra", RecurringRuleKind.Debt, 153.30m, [3], null, "Deudas", null),
        ("Cuscatlán Extra 1", RecurringRuleKind.Debt, 57.67m, [19], null, "Deudas", null),
        ("Cuscatlán Extra 2", RecurringRuleKind.Debt, 25.90m, [19], null, "Deudas", null)
    ];

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

        var now = clock.UtcNow;
        var changed = false;

        if (!await db.Accounts.AnyAsync(account => account.Type == AccountType.Savings, cancellationToken))
        {
            db.Accounts.Add(new Account
            {
                Id = Guid.NewGuid(),
                Name = "Ahorro",
                Type = AccountType.Savings,
                OpeningBalance = 0m,
                CreatedAtUtc = now
            });
            changed = true;
        }

        var seedDefaults = configuration.GetValue<bool?>("Seed:Defaults") ?? true;
        var hasDefaultData = await db.Categories.AnyAsync(cancellationToken) ||
                             await db.Accounts.AnyAsync(account => account.Type != AccountType.Savings, cancellationToken);
        if (seedDefaults && !hasDefaultData)
        {
            foreach (var name in ExpenseCategories)
            {
                db.Categories.Add(new Category
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Kind = CategoryKind.Expense,
                    CreatedAtUtc = now
                });
            }

            foreach (var name in IncomeCategories)
            {
                db.Categories.Add(new Category
                {
                    Id = Guid.NewGuid(),
                    Name = name,
                    Kind = CategoryKind.Income,
                    CreatedAtUtc = now
                });
            }

            foreach (var card in CalendarCards)
            {
                db.Accounts.Add(new Account
                {
                    Id = Guid.NewGuid(),
                    Name = card.Name,
                    Type = AccountType.Card,
                    OpeningBalance = 0m,
                    CutoffDay = card.CutoffDay,
                    DueDay = card.DueDay,
                    CreatedAtUtc = now
                });
            }

            changed = true;
            logger.LogInformation("Seeded default categories and calendar cards.");
        }

        if (changed)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        if (seedDefaults && !await db.RecurringRules.AnyAsync(cancellationToken))
        {
            var categories = await db.Categories.ToListAsync(cancellationToken);
            Category? FindExpense(string name) => categories.FirstOrDefault(category =>
                category.Kind == CategoryKind.Expense &&
                string.Equals(category.Name, name, StringComparison.OrdinalIgnoreCase));
            var fallback = FindExpense("Otros") ?? FindExpense("Deudas") ?? categories.FirstOrDefault(category => category.Kind == CategoryKind.Expense);
            var debtCategory = FindExpense("Deudas") ?? fallback;
            if (fallback is not null && debtCategory is not null)
            {
                foreach (var rule in DefaultRules)
                {
                    var category = rule.Kind == RecurringRuleKind.Debt
                        ? debtCategory
                        : FindExpense(rule.CategoryName) ?? fallback;
                    db.RecurringRules.Add(new RecurringRule
                    {
                        Id = Guid.NewGuid(),
                        Name = rule.Name,
                        Kind = rule.Kind,
                        Amount = rule.Amount,
                        CategoryId = category.Id,
                        DaysCsv = rule.Days is { Length: > 0 } ? string.Join(",", rule.Days) : null,
                        WeekdaysCsv = rule.Weekdays is { Length: > 0 } ? string.Join(",", rule.Weekdays) : null,
                        DayAmountsJson = RuleSchedule.SerializeDayAmounts(rule.DayAmounts),
                        CreatedAtUtc = now
                    });
                }

                await db.SaveChangesAsync(cancellationToken);
                logger.LogInformation("Seeded default recurring calendar rules.");
            }
        }
    }
}
