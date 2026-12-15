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
    }
}
