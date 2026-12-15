using System.Net;
using System.Net.Http.Json;
using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Budgets;
using ControlFinanzas.Api.Application.Categories;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Application.Savings;
using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Tests;

public sealed class FlowTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static TestAppFactory NewFactory(bool seed = false) =>
        new(seed, timeProvider: new FixedTimeProvider(FixedUtc));

    private static async Task<T> ReadOkAsync<T>(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Expected success but got {(int)response.StatusCode}: {body}");
        return System.Text.Json.JsonSerializer.Deserialize<T>(body, TestAppFactory.JsonOptions)!;
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == status, $"Expected {(int)status} but got {(int)response.StatusCode}: {body}");
        using var document = System.Text.Json.JsonDocument.Parse(body);
        Assert.Equal(code, document.RootElement.GetProperty("code").GetString());
        Assert.False(string.IsNullOrWhiteSpace(document.RootElement.GetProperty("message").GetString()));
    }

    private static async Task<AccountDto> CreateAccountAsync(
        HttpClient client,
        string name,
        string type,
        decimal? initialAmount = null,
        decimal? creditLimit = null,
        int? cutoffDay = null,
        int? dueDay = null)
    {
        var response = await client.PostAsJsonAsync("/api/accounts", new
        {
            name,
            type,
            initialAmount,
            creditLimit,
            cutoffDay,
            dueDay
        });
        return await ReadOkAsync<AccountDto>(response);
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name, string kind)
    {
        var response = await client.PostAsJsonAsync("/api/categories", new { name, kind });
        return await ReadOkAsync<CategoryDto>(response);
    }

    [Fact]
    public async Task Seed_creates_default_categories_savings_and_calendar_cards()
    {
        using var factory = NewFactory(seed: true);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var accounts = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(8, accounts.Count);
        var savings = Assert.Single(accounts.Where(account => account.Type == "savings"));
        Assert.Equal("Ahorro", savings.Name);
        Assert.Equal(0m, savings.Balance);
        var cards = accounts.Where(account => account.Type == "card").ToList();
        Assert.Equal(7, cards.Count);
        var bac = Assert.Single(cards.Where(card => card.Name == "BAC"));
        Assert.Equal(3, bac.CutoffDay);
        Assert.Equal(25, bac.DueDay);
        Assert.Equal(new DateOnly(2027, 1, 3), bac.NextCutoffDate);
        Assert.Equal(new DateOnly(2026, 12, 25), bac.NextDueDate);
        Assert.Equal(0m, bac.Debt);

        var categories = await ReadOkAsync<List<CategoryDto>>(await client.GetAsync("/api/categories"));
        Assert.Equal(12, categories.Count);
        Assert.Contains(categories, category => category.Name == "Alimentación" && category.Kind == "expense");
        Assert.Contains(categories, category => category.Name == "Salario" && category.Kind == "income");
    }

    [Fact]
    public async Task Card_expense_payment_income_adjustment_and_budget_flow()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 1000m);
        Assert.Equal(1000m, bank.Balance);
        var comida = await CreateCategoryAsync(client, "Comida", "expense");
        var devoluciones = await CreateCategoryAsync(client, "Devoluciones", "income");
        var card = await CreateAccountAsync(client, "BAC", "card", initialAmount: 100m, creditLimit: 500m, cutoffDay: 20, dueDay: 16);
        Assert.Equal(-100m, card.Balance);
        Assert.Equal(100m, card.Debt);
        Assert.Equal(400m, card.AvailableCredit);
        Assert.Equal(new DateOnly(2026, 12, 20), card.NextCutoffDate);
        Assert.Equal(new DateOnly(2026, 12, 16), card.NextDueDate);

        var budget = await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new
        {
            month = "2026-12",
            categoryId = comida.Id,
            amount = 200m
        }));
        Assert.Equal(0m, budget.Spent);
        Assert.Equal(200m, budget.Remaining);

        var expenseResponse = await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "expense",
            amount = 50m,
            date = "2026-12-10",
            fromAccountId = card.Id,
            categoryId = comida.Id,
            note = "super"
        });
        var expense = await ReadOkAsync<TransactionDto>(expenseResponse);
        Assert.Equal("expense", expense.Type);
        Assert.Equal("BAC", expense.FromAccountName);
        Assert.Equal("Comida", expense.CategoryName);

        var accountsAfterExpense = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        var cardAfterExpense = Assert.Single(accountsAfterExpense.Where(account => account.Id == card.Id));
        Assert.Equal(150m, cardAfterExpense.Debt);
        Assert.Equal(350m, cardAfterExpense.AvailableCredit);
        Assert.Equal(1000m, Assert.Single(accountsAfterExpense.Where(account => account.Id == bank.Id)).Balance);

        var budgetsAfterExpense = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(50m, Assert.Single(budgetsAfterExpense.Items).Spent);
        Assert.Equal(150m, Assert.Single(budgetsAfterExpense.Items).Remaining);

        var transfer = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "transfer",
            amount = 80m,
            date = "2026-12-12",
            fromAccountId = bank.Id,
            toAccountId = card.Id,
            note = "pago tarjeta"
        }));
        Assert.Equal("transfer", transfer.Type);
        var accountsAfterPayment = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(920m, Assert.Single(accountsAfterPayment.Where(account => account.Id == bank.Id)).Balance);
        Assert.Equal(70m, Assert.Single(accountsAfterPayment.Where(account => account.Id == card.Id)).Debt);
        var budgetsAfterPayment = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(50m, Assert.Single(budgetsAfterPayment.Items).Spent);

        var income = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "income",
            amount = 20m,
            date = "2026-12-13",
            toAccountId = card.Id,
            categoryId = devoluciones.Id,
            note = "devolucion"
        }));
        Assert.Equal("income", income.Type);
        var accountsAfterIncome = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(50m, Assert.Single(accountsAfterIncome.Where(account => account.Id == card.Id)).Debt);

        var listAfterIncome = await ReadOkAsync<TransactionListDto>(
            await client.GetAsync("/api/transactions?from=2026-12-01&to=2026-12-31"));
        Assert.Equal(50m, listAfterIncome.TotalExpenses);
        Assert.Equal(20m, listAfterIncome.TotalIncome);

        var adjustCard = await ReadOkAsync<AdjustAccountResultDto>(await client.PostAsJsonAsync(
            $"/api/accounts/{card.Id}/adjust",
            new { actualBalance = 75m, date = "2026-12-14", note = "cuadre" }));
        Assert.Equal("adjustment", adjustCard.Movement.Type);
        Assert.Equal(25m, adjustCard.Movement.Amount);
        Assert.Equal(card.Id, adjustCard.Movement.FromAccountId);
        Assert.Equal(75m, adjustCard.Account.Debt);

        var adjustBank = await ReadOkAsync<AdjustAccountResultDto>(await client.PostAsJsonAsync(
            $"/api/accounts/{bank.Id}/adjust",
            new { actualBalance = 900m, date = "2026-12-14" }));
        Assert.Equal(20m, adjustBank.Movement.Amount);
        Assert.Equal(900m, adjustBank.Account.Balance);

        var noChange = await client.PostAsJsonAsync($"/api/accounts/{bank.Id}/adjust", new { actualBalance = 900m });
        await AssertErrorAsync(noChange, HttpStatusCode.Conflict, "NO_ADJUSTMENT_NEEDED");

        var adjustments = await ReadOkAsync<TransactionListDto>(
            await client.GetAsync("/api/transactions?from=2026-12-01&to=2026-12-31&type=adjustment"));
        Assert.Equal(2, adjustments.Items.Count);
        Assert.Equal(0m, adjustments.TotalExpenses);
        Assert.Equal(0m, adjustments.TotalIncome);

        var budgetsAfterAdjust = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(50m, Assert.Single(budgetsAfterAdjust.Items).Spent);

        var updatedExpense = await ReadOkAsync<TransactionDto>(await client.PutAsJsonAsync(
            $"/api/transactions/{expense.Id}",
            new
            {
                type = "expense",
                amount = 60m,
                date = "2026-12-10",
                fromAccountId = card.Id,
                categoryId = comida.Id,
                note = "super corregido"
            }));
        Assert.Equal(60m, updatedExpense.Amount);
        var accountsAfterUpdate = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(85m, Assert.Single(accountsAfterUpdate.Where(account => account.Id == card.Id)).Debt);
        var budgetsAfterUpdate = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(60m, Assert.Single(budgetsAfterUpdate.Items).Spent);

        var delete = await client.DeleteAsync($"/api/transactions/{expense.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var accountsAfterDelete = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(25m, Assert.Single(accountsAfterDelete.Where(account => account.Id == card.Id)).Debt);
        var budgetsAfterDelete = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(0m, Assert.Single(budgetsAfterDelete.Items).Spent);
    }

    [Fact]
    public async Task Validation_rules_return_Spanish_errors()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 100m);
        var expenseCategory = await CreateCategoryAsync(client, "Comida", "expense");
        var incomeCategory = await CreateCategoryAsync(client, "Salario", "income");
        var card = await CreateAccountAsync(client, "Tarjeta", "card");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/transactions", new
            {
                type = "expense",
                amount = 0m,
                date = "2026-12-10",
                fromAccountId = bank.Id,
                categoryId = expenseCategory.Id
            }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/transactions", new
            {
                type = "expense",
                amount = 10m,
                date = "2026-12-10",
                fromAccountId = bank.Id,
                categoryId = incomeCategory.Id
            }),
            HttpStatusCode.BadRequest,
            "INVALID_CATEGORY_KIND");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/transactions", new
            {
                type = "transfer",
                amount = 10m,
                date = "2026-12-10",
                fromAccountId = bank.Id,
                toAccountId = bank.Id
            }),
            HttpStatusCode.BadRequest,
            "SAME_ACCOUNT");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/transactions", new
            {
                type = "transfer",
                amount = 10m,
                date = "2026-12-10",
                fromAccountId = bank.Id,
                toAccountId = card.Id,
                categoryId = expenseCategory.Id
            }),
            HttpStatusCode.BadRequest,
            "INVALID_CATEGORY");

        var expense = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "expense",
            amount = 15m,
            date = "2026-12-10",
            fromAccountId = bank.Id,
            categoryId = expenseCategory.Id
        }));
        await AssertErrorAsync(
            await client.PutAsJsonAsync($"/api/transactions/{expense.Id}", new
            {
                type = "income",
                amount = 15m,
                date = "2026-12-10",
                toAccountId = bank.Id,
                categoryId = incomeCategory.Id
            }),
            HttpStatusCode.BadRequest,
            "TRANSACTION_TYPE_IMMUTABLE");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/accounts", new { name = "Otra", type = "savings" }),
            HttpStatusCode.BadRequest,
            "SAVINGS_ACCOUNT_PROTECTED");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/accounts", new { name = "Tarjeta 2", type = "card", cutoffDay = 32 }),
            HttpStatusCode.BadRequest,
            "INVALID_DAY");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/accounts", new { name = "Banco 2", type = "bank", creditLimit = 100m }),
            HttpStatusCode.BadRequest,
            "INVALID_CARD_FIELDS");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/accounts", new { name = "Banco", type = "bank" }),
            HttpStatusCode.Conflict,
            "ACCOUNT_NAME_TAKEN");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/categories", new { name = "comida", kind = "expense" }),
            HttpStatusCode.Conflict,
            "CATEGORY_NAME_TAKEN");

        var archive = await client.PostAsync($"/api/accounts/{bank.Id}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/transactions", new
            {
                type = "expense",
                amount = 10m,
                date = "2026-12-10",
                fromAccountId = bank.Id,
                categoryId = expenseCategory.Id
            }),
            HttpStatusCode.BadRequest,
            "ACCOUNT_ARCHIVED");
        var restored = await ReadOkAsync<AccountDto>(await client.PostAsync($"/api/accounts/{bank.Id}/restore", null));
        Assert.False(restored.IsArchived);
    }

    [Fact]
    public async Task Budget_copy_previous_does_not_overwrite_and_spending_filters_by_month_and_type()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var categoryA = await CreateCategoryAsync(client, "Comida", "expense");
        var categoryB = await CreateCategoryAsync(client, "Transporte", "expense");
        var card = await CreateAccountAsync(client, "Tarjeta", "card");
        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 1000m);

        await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new { month = "2026-11", categoryId = categoryA.Id, amount = 100m }));
        await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new { month = "2026-11", categoryId = categoryB.Id, amount = 50m }));
        await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new { month = "2026-12", categoryId = categoryA.Id, amount = 70m }));

        var copy = await ReadOkAsync<CopyBudgetResultDto>(await client.PostAsJsonAsync(
            "/api/budgets/copy-previous",
            new { month = "2026-12" }));
        Assert.Equal(1, copy.Copied);

        var december = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(2, december.Items.Count);
        Assert.Equal(70m, Assert.Single(december.Items.Where(item => item.CategoryId == categoryA.Id)).Amount);
        Assert.Equal(50m, Assert.Single(december.Items.Where(item => item.CategoryId == categoryB.Id)).Amount);
        Assert.Equal(120m, december.TotalBudgeted);

        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "expense", amount = 30m, date = "2026-12-02", fromAccountId = card.Id, categoryId = categoryA.Id
        }));
        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "expense", amount = 90m, date = "2026-11-30", fromAccountId = card.Id, categoryId = categoryA.Id
        }));
        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "expense", amount = 999m, date = "2027-01-01", fromAccountId = card.Id, categoryId = categoryA.Id
        }));
        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", new
        {
            type = "transfer", amount = 40m, date = "2026-12-03", fromAccountId = bank.Id, toAccountId = card.Id
        }));

        var afterSpending = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        var itemA = Assert.Single(afterSpending.Items.Where(item => item.CategoryId == categoryA.Id));
        Assert.Equal(30m, itemA.Spent);
        Assert.Equal(40m, itemA.Remaining);
        Assert.Equal(0m, Assert.Single(afterSpending.Items.Where(item => item.CategoryId == categoryB.Id)).Spent);
        Assert.Equal(30m, afterSpending.TotalSpent);
        Assert.Equal(90m, afterSpending.TotalRemaining);

        var november = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-11"));
        Assert.Equal(90m, Assert.Single(november.Items.Where(item => item.CategoryId == categoryA.Id)).Spent);

        var updatedBudget = await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new
        {
            month = "2026-12", categoryId = categoryA.Id, amount = 80m
        }));
        Assert.Equal(80m, updatedBudget.Amount);
        Assert.Equal(30m, updatedBudget.Spent);
        Assert.Equal(50m, updatedBudget.Remaining);

        var budgetB = Assert.Single(afterSpending.Items.Where(item => item.CategoryId == categoryB.Id));
        var deleteResponse = await client.DeleteAsync($"/api/budgets/{budgetB.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        var afterDelete = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Single(afterDelete.Items);

        await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/budgets", new { month = "2026-12", categoryId = categoryA.Id, amount = 0m }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");
        await AssertErrorAsync(
            await client.PutAsJsonAsync("/api/budgets", new { month = "2026-12", categoryId = Guid.NewGuid(), amount = 10m }),
            HttpStatusCode.BadRequest,
            "CATEGORY_NOT_FOUND");
    }

    [Fact]
    public async Task Savings_entries_and_withdrawals_update_balance_without_affecting_budget_or_totals()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 500m);
        await CreateAccountAsync(client, "Tarjeta", "card");
        var category = await CreateCategoryAsync(client, "Comida", "expense");
        await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new
        {
            month = "2026-12", categoryId = category.Id, amount = 100m
        }));

        var initial = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(0m, initial.Balance);
        Assert.Empty(initial.Movements);

        var entry = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/entries", new
        {
            amount = 100m, date = "2026-12-05", note = "primer ahorro"
        }));
        Assert.Equal("savings", entry.Type);
        Assert.Null(entry.FromAccountId);
        Assert.Equal(initial.Account.Id, entry.ToAccountId);
        Assert.Equal("Ahorro", entry.ToAccountName);

        var afterEntry = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(100m, afterEntry.Balance);
        Assert.Equal(500m, Assert.Single((await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"))).Where(a => a.Id == bank.Id)).Balance);

        var withdrawal = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/withdrawals", new
        {
            amount = 30m, date = "2026-12-06", note = "retiro"
        }));
        Assert.Equal("savings", withdrawal.Type);
        Assert.Equal(initial.Account.Id, withdrawal.FromAccountId);
        Assert.Null(withdrawal.ToAccountId);

        var afterWithdrawal = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(70m, afterWithdrawal.Balance);
        Assert.Equal(2, afterWithdrawal.Movements.Count);
        Assert.Equal(500m, Assert.Single((await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"))).Where(a => a.Id == bank.Id)).Balance);

        var transactions = await ReadOkAsync<TransactionListDto>(
            await client.GetAsync("/api/transactions?from=2026-12-01&to=2026-12-31"));
        Assert.Equal(0m, transactions.TotalExpenses);
        Assert.Equal(0m, transactions.TotalIncome);
        var budget = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(0m, Assert.Single(budget.Items).Spent);

        var adjusted = await ReadOkAsync<AdjustAccountResultDto>(await client.PostAsJsonAsync(
            $"/api/accounts/{initial.Account.Id}/adjust",
            new { actualBalance = 80m, date = "2026-12-07", note = "redondeo" }));
        Assert.Equal(10m, adjusted.Movement.Amount);
        Assert.Equal(initial.Account.Id, adjusted.Movement.ToAccountId);
        Assert.Equal(80m, adjusted.Account.Balance);

        await AssertErrorAsync(
            await client.PostAsync($"/api/accounts/{initial.Account.Id}/archive", null),
            HttpStatusCode.BadRequest,
            "SAVINGS_ACCOUNT_PROTECTED");

        var final = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(3, final.Movements.Count);
        Assert.Equal(80m, final.Balance);
    }

    [Fact]
    public async Task Savings_entry_and_withdrawal_auto_update_single_active_goal_and_reconcile_on_edit_delete()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var goal = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Ahorro Por Inercia",
            targetAmount = 500m
        }));
        var savings = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));

        var entry = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/entries", new
        {
            amount = 100m, date = "2026-12-05", note = "ahorro del mes"
        }));
        var afterEntry = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(100m, afterEntry.SavedAmount);
        Assert.Equal(400m, afterEntry.Remaining);
        var contribution = Assert.Single(afterEntry.Movements);
        Assert.Equal("contribution", contribution.Type);
        Assert.Equal(100m, contribution.Amount);
        Assert.Equal("ahorro del mes", contribution.Note);

        var withdrawal = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/withdrawals", new
        {
            amount = 30m, date = "2026-12-06", note = "retiro"
        }));
        var afterWithdrawal = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(70m, afterWithdrawal.SavedAmount);
        Assert.Equal(2, afterWithdrawal.Movements.Count);
        Assert.Equal("withdrawal", afterWithdrawal.Movements[0].Type);
        Assert.Equal(30m, afterWithdrawal.Movements[0].Amount);

        // Editing a savings movement recalculates the linked goal movement instead of duplicating it.
        var updatedEntry = await ReadOkAsync<TransactionDto>(await client.PutAsJsonAsync(
            $"/api/transactions/{entry.Id}",
            new
            {
                type = "savings",
                amount = 120m,
                date = "2026-12-05",
                fromAccountId = (Guid?)null,
                toAccountId = savings.Account.Id,
                categoryId = (Guid?)null,
                note = "ahorro corregido"
            }));
        Assert.Equal(120m, updatedEntry.Amount);
        var afterEdit = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(90m, afterEdit.SavedAmount);
        Assert.Equal(2, afterEdit.Movements.Count);

        // Editing a withdrawal updates its amount too.
        await ReadOkAsync<TransactionDto>(await client.PutAsJsonAsync(
            $"/api/transactions/{withdrawal.Id}",
            new
            {
                type = "savings",
                amount = 45m,
                date = "2026-12-06",
                fromAccountId = savings.Account.Id,
                toAccountId = (Guid?)null,
                categoryId = (Guid?)null,
                note = "retiro corregido"
            }));
        var afterWithdrawalEdit = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(75m, afterWithdrawalEdit.SavedAmount);

        // A withdrawal larger than the goal savings floors the goal at zero.
        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/withdrawals", new
        {
            amount = 200m, date = "2026-12-07"
        }));
        var floored = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(0m, floored.SavedAmount);
        Assert.Equal(500m, floored.Remaining);

        // Deleting a savings movement removes its goal link and recalculates the goal savings.
        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/entries", new
        {
            amount = 50m, date = "2026-12-08"
        }));
        var afterSecondEntry = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(50m, afterSecondEntry.SavedAmount);

        var deleteResponse = await client.DeleteAsync($"/api/transactions/{entry.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
        var afterDelete = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(0m, afterDelete.SavedAmount);

        var deletedEntryList = await ReadOkAsync<TransactionListDto>(
            await client.GetAsync("/api/transactions?from=2026-12-01&to=2026-12-31&type=savings"));
        Assert.DoesNotContain(deletedEntryList.Items, item => item.Id == entry.Id);
    }

    [Fact]
    public async Task Savings_entry_requires_goal_when_multiple_active_goals_exist()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var trip = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Viaje", targetAmount = 500m
        }));
        var emergency = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Emergencias", targetAmount = 300m
        }));

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/savings/entries", new { amount = 50m, date = "2026-12-05" }),
            HttpStatusCode.BadRequest,
            "GOAL_REQUIRED");

        var entry = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/entries", new
        {
            amount = 50m, date = "2026-12-05", goalId = emergency.Id
        }));
        Assert.Equal("savings", entry.Type);
        var goals = await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals"));
        Assert.Equal(0m, Assert.Single(goals.Where(goal => goal.Id == trip.Id)).SavedAmount);
        Assert.Equal(50m, Assert.Single(goals.Where(goal => goal.Id == emergency.Id)).SavedAmount);

        await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/withdrawals", new
        {
            amount = 20m, date = "2026-12-06", goalId = emergency.Id
        }));
        var afterWithdrawal = await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals"));
        Assert.Equal(30m, Assert.Single(afterWithdrawal.Where(goal => goal.Id == emergency.Id)).SavedAmount);
        Assert.Equal(0m, Assert.Single(afterWithdrawal.Where(goal => goal.Id == trip.Id)).SavedAmount);
    }

    [Fact]
    public async Task Calendar_day_31_is_clamped_to_month_end()
    {
        var february = new FixedTimeProvider(new DateTimeOffset(2026, 2, 15, 18, 0, 0, TimeSpan.Zero));
        using var factory = new TestAppFactory(timeProvider: february);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var card = await CreateAccountAsync(client, "Tarjeta 31", "card", cutoffDay: 31, dueDay: 30);
        Assert.Equal(new DateOnly(2026, 2, 28), card.NextCutoffDate);
        Assert.Equal(new DateOnly(2026, 2, 28), card.NextDueDate);
    }
}
