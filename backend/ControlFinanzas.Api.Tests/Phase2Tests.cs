using System.Net;
using System.Net.Http.Json;
using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Budgets;
using ControlFinanzas.Api.Application.Calendar;
using ControlFinanzas.Api.Application.Categories;
using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Application.Reports;
using ControlFinanzas.Api.Application.Savings;
using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Tests;

public sealed class Phase2Tests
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
    }

    private static async Task<CategoryDto> CreateCategoryAsync(HttpClient client, string name, string kind)
    {
        return await ReadOkAsync<CategoryDto>(await client.PostAsJsonAsync("/api/categories", new { name, kind }));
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
        return await ReadOkAsync<AccountDto>(await client.PostAsJsonAsync("/api/accounts", new
        {
            name,
            type,
            initialAmount,
            creditLimit,
            cutoffDay,
            dueDay
        }));
    }

    private static async Task<RecurringRuleDto> CreateRuleAsync(
        HttpClient client,
        string name,
        string kind,
        decimal amount,
        Guid categoryId,
        Guid? accountId = null,
        int[]? days = null,
        int[]? weekdays = null)
    {
        var response = await client.PostAsJsonAsync("/api/recurring-rules", new
        {
            name,
            kind,
            amount,
            categoryId,
            accountId,
            days,
            weekdays
        });
        return await ReadOkAsync<RecurringRuleDto>(response);
    }

    [Fact]
    public async Task Seed_creates_default_rules_and_calendar_totals()
    {
        using var factory = NewFactory(seed: true);
        using var client = await factory.CreateAuthenticatedClientAsync();

        var rules = await ReadOkAsync<List<RecurringRuleDto>>(await client.GetAsync("/api/recurring-rules"));
        Assert.Equal(16, rules.Count);
        Assert.Equal(11, rules.Count(rule => rule.Kind == "expense"));
        Assert.Equal(5, rules.Count(rule => rule.Kind == "debt"));
        var gasolina = Assert.Single(rules.Where(rule => rule.Name == "Gasolina"));
        Assert.Equal([9, 20, 25], gasolina.Days);
        Assert.Equal(98.90m, gasolina.Amount);
        Assert.Equal(3, gasolina.DayAmounts.Count);
        Assert.Equal([9, 20, 25], gasolina.DayAmounts.Select(item => item.Day).ToArray());
        Assert.Equal([35m, 40m, 40m], gasolina.DayAmounts.Select(item => item.GrossAmount).ToArray());
        Assert.Equal([2.10m, 4m, 10m], gasolina.DayAmounts.Select(item => item.Discount).ToArray());
        Assert.Equal([32.90m, 36m, 30m], gasolina.DayAmounts.Select(item => item.Total).ToArray());
        var comida = Assert.Single(rules.Where(rule => rule.Name == "Comida"));
        Assert.Equal([2, 4], comida.Weekdays);
        Assert.Empty(comida.DayAmounts);

        var calendar = await ReadOkAsync<CalendarDto>(await client.GetAsync(
            "/api/calendar?from=2026-12-01&to=2027-12-31"));
        Assert.Equal(573.90m, calendar.FixedTotal);
        Assert.Equal(647.87m, calendar.DebtTotal);
        Assert.Equal(1221.77m, calendar.MonthlyCommitment);
        var decemberGasolina = calendar.Events
            .Where(item => item.Name == "Gasolina" && item.Date.Year == 2026 && item.Date.Month == 12)
            .OrderBy(item => item.Date)
            .ToList();
        Assert.Equal([9, 20, 25], decemberGasolina.Select(item => item.Date.Day).ToArray());
        Assert.Equal([32.90m, 36m, 30m], decemberGasolina.Select(item => item.Amount).ToArray());
        Assert.Contains("gasto 35,00 US$", decemberGasolina[0].Detail);
        Assert.Contains("descuento 2,10 US$", decemberGasolina[0].Detail);
        Assert.Contains("gasto 40,00 US$", decemberGasolina[2].Detail);
        Assert.Contains("descuento 10,00 US$", decemberGasolina[2].Detail);
        Assert.Contains(calendar.Events, item => item.Name == "Pago BAC" && item.Type == "cardPayment" && item.Date == new DateOnly(2026, 12, 25));
        Assert.Contains(calendar.Events, item => item.Name == "Corte BAC" && item.Type == "cardCutoff" && item.Date == new DateOnly(2026, 12, 3));
    }

    [Fact]
    public async Task Calendar_generates_occurrences_from_rules_and_cards()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var food = await CreateCategoryAsync(client, "Alimentación", "expense");
        var transport = await CreateCategoryAsync(client, "Transporte", "expense");
        var debt = await CreateCategoryAsync(client, "Deudas", "expense");
        var other = await CreateCategoryAsync(client, "Otros", "expense");
        await CreateAccountAsync(client, "BAC", "card", creditLimit: 500m, cutoffDay: 3, dueDay: 25);

        var gasolina = await CreateRuleAsync(client, "Gasolina", "expense", 100m, transport.Id, days: [9, 20, 25]);
        await CreateRuleAsync(client, "Comida", "expense", 50m, food.Id, weekdays: [2, 4]);
        await CreateRuleAsync(client, "Banco", "debt", 240m, debt.Id, days: [30]);
        await CreateRuleAsync(client, "Aporte", "expense", 60m, other.Id, days: [30]);

        var calendar = await ReadOkAsync<CalendarDto>(await client.GetAsync(
            "/api/calendar?from=2026-12-01&to=2027-02-28"));
        Assert.Equal(210m, calendar.FixedTotal);
        Assert.Equal(240m, calendar.DebtTotal);
        Assert.Equal(450m, calendar.MonthlyCommitment);

        var december = calendar.Events.Where(item => item.Date.Year == 2026 && item.Date.Month == 12).ToList();
        var gasolinaEvents = december.Where(item => item.Name == "Gasolina").ToList();
        Assert.Equal([9, 20, 25], gasolinaEvents.Select(item => item.Date.Day).ToArray());
        Assert.All(gasolinaEvents, item => Assert.Equal(100m / 3m, item.Amount));
        Assert.All(gasolinaEvents, item => Assert.Contains("parte de 100,00 US$", item.Detail));
        Assert.All(gasolinaEvents, item => Assert.Equal("expense", item.Type));
        Assert.Equal(gasolina.Id, gasolinaEvents[0].RecurringRuleId);

        var comidaEvents = december.Where(item => item.Name == "Comida").ToList();
        Assert.NotEmpty(comidaEvents);
        Assert.All(comidaEvents, item => Assert.True(item.Detail.EndsWith("martes") || item.Detail.EndsWith("jueves")));
        Assert.Equal(50m, comidaEvents.Sum(item => item.Amount ?? 0m));

        var february = calendar.Events.Where(item => item.Date.Year == 2027 && item.Date.Month == 2).ToList();
        Assert.Contains(february, item => item.Name == "Banco" && item.Date == new DateOnly(2027, 2, 28));
        Assert.Contains(february, item => item.Name == "Aporte" && item.Date == new DateOnly(2027, 2, 28) && item.Amount == 60m);
        Assert.Contains(december, item => item.Name == "Corte BAC" && item.Date == new DateOnly(2026, 12, 3));
        Assert.Contains(december, item => item.Name == "Pago BAC" && item.Date == new DateOnly(2026, 12, 25));

        // Ordering: on day 3 debt/card events come before expenses/cutoff per type order.
        var day3 = december.Where(item => item.Date.Day == 3).ToList();
        Assert.Equal(day3.OrderBy(item => item.Date).Select(item => item.Type).ToList(), day3.Select(item => item.Type).ToList());

        // Archive a rule: events and totals disappear.
        var archived = await client.PostAsync($"/api/recurring-rules/{gasolina.Id}/archive", null);
        Assert.Equal(HttpStatusCode.OK, archived.StatusCode);
        var afterArchive = await ReadOkAsync<CalendarDto>(await client.GetAsync(
            "/api/calendar?from=2026-12-01&to=2026-12-31"));
        Assert.DoesNotContain(afterArchive.Events, item => item.Name == "Gasolina");
        Assert.Equal(110m, afterArchive.FixedTotal);
        var allRules = await ReadOkAsync<List<RecurringRuleDto>>(await client.GetAsync("/api/recurring-rules?includeArchived=true"));
        Assert.True(Assert.Single(allRules.Where(rule => rule.Id == gasolina.Id)).IsArchived);

        // Range validation.
        await AssertErrorAsync(
            await client.GetAsync("/api/calendar?from=2026-12-01&to=2028-12-31"),
            HttpStatusCode.BadRequest,
            "INVALID_DATE_RANGE");
    }

    [Fact]
    public async Task Recurring_rule_validation_rejects_bad_schedules_and_categories()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var expense = await CreateCategoryAsync(client, "Servicios", "expense");
        var income = await CreateCategoryAsync(client, "Salario", "income");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "expense", amount = 10m, categoryId = expense.Id, days = Array.Empty<int>(), weekdays = Array.Empty<int>() }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "expense", amount = 10m, categoryId = expense.Id, days = new[] { 5 }, weekdays = new[] { 2 } }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "expense", amount = 10m, categoryId = expense.Id, days = new[] { 32 } }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "expense", amount = 10m, categoryId = expense.Id, weekdays = new[] { 8 } }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "expense", amount = 10m, categoryId = income.Id, days = new[] { 5 } }),
            HttpStatusCode.BadRequest,
            "INVALID_CATEGORY_KIND");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "", kind = "expense", amount = 10m, categoryId = expense.Id, days = new[] { 5 } }),
            HttpStatusCode.BadRequest,
            "INVALID_NAME");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new { name = "X", kind = "other", amount = 10m, categoryId = expense.Id, days = new[] { 5 } }),
            HttpStatusCode.BadRequest,
            "INVALID_RULE_KIND");
    }

    [Fact]
    public async Task Recurring_rule_supports_per_day_gross_and_discount_amounts()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var transport = await CreateCategoryAsync(client, "Transporte", "expense");

        var create = await ReadOkAsync<RecurringRuleDto>(await client.PostAsJsonAsync("/api/recurring-rules", new
        {
            name = "Gasolina",
            kind = "expense",
            categoryId = transport.Id,
            dayAmounts = new[]
            {
                new { day = 20, grossAmount = 40m, discount = 4m },
                new { day = 9, grossAmount = 35m, discount = 2.1m },
                new { day = 25, grossAmount = 40m, discount = 10m }
            }
        }));
        Assert.Equal(98.90m, create.Amount);
        Assert.Equal([9, 20, 25], create.Days);
        Assert.Equal([32.90m, 36m, 30m], create.DayAmounts.Select(item => item.Total).ToArray());
        Assert.Equal([35m, 40m, 40m], create.DayAmounts.Select(item => item.GrossAmount).ToArray());

        var calendar = await ReadOkAsync<CalendarDto>(await client.GetAsync(
            "/api/calendar?from=2026-12-01&to=2027-01-31"));
        var december = calendar.Events.Where(item => item.Name == "Gasolina" && item.Date.Month == 12).OrderBy(item => item.Date).ToList();
        Assert.Equal([32.90m, 36m, 30m], december.Select(item => item.Amount).ToArray());
        Assert.Equal("Transporte · gasto 35,00 US$ · descuento 2,10 US$", december[0].Detail);
        Assert.Equal("Transporte · gasto 40,00 US$ · descuento 10,00 US$", december[2].Detail);
        Assert.Equal(98.90m, calendar.FixedTotal);
        var january = calendar.Events.Where(item => item.Name == "Gasolina" && item.Date.Month == 1).OrderBy(item => item.Date).ToList();
        Assert.Equal([9, 20, 25], january.Select(item => item.Date.Day).ToArray());

        var updated = await ReadOkAsync<RecurringRuleDto>(await client.PutAsJsonAsync(
            $"/api/recurring-rules/{create.Id}",
            new
            {
                name = "Gasolina",
                kind = "expense",
                amount = 100m,
                categoryId = transport.Id,
                days = new[] { 9, 20, 25 }
            }));
        Assert.Empty(updated.DayAmounts);
        Assert.Equal(100m, updated.Amount);

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new
            {
                name = "Dup", kind = "expense", categoryId = transport.Id,
                dayAmounts = new[]
                {
                    new { day = 9, grossAmount = 10m, discount = 1m },
                    new { day = 9, grossAmount = 20m, discount = 2m }
                }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new
            {
                name = "Fuera", kind = "expense", categoryId = transport.Id,
                dayAmounts = new[] { new { day = 32, grossAmount = 10m, discount = 1m } }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new
            {
                name = "Dcto", kind = "expense", categoryId = transport.Id,
                dayAmounts = new[] { new { day = 9, grossAmount = 40m, discount = 40m } }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/recurring-rules", new
            {
                name = "Mixto", kind = "expense", categoryId = transport.Id, weekdays = new[] { 2 },
                dayAmounts = new[] { new { day = 9, grossAmount = 10m, discount = 1m } }
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SCHEDULE");
    }

    [Fact]
    public async Task Calendar_pay_savings_rule_creates_savings_entry_and_goal_contribution()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var savingsCategory = await CreateCategoryAsync(client, "Ahorro", "expense");
        var goal = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Ahorro Por Inercia",
            targetAmount = 500m
        }));
        var rule = await CreateRuleAsync(client, "Ahorro Empresarial", "expense", 50m, savingsCategory.Id, days: [30]);

        var january = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2027-01-30",
            amount = 50m
        }));
        Assert.Equal("savings", january.Type);
        Assert.Null(january.FromAccountId);
        Assert.Equal("Ahorro", january.ToAccountName);
        Assert.Equal(rule.Id, january.RecurringRuleId);
        Assert.Equal(new DateOnly(2027, 1, 30), january.OccurrenceDate);

        var savingsAfterJanuary = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(50m, savingsAfterJanuary.Balance);
        Assert.Single(savingsAfterJanuary.Movements);
        var goalAfterJanuary = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(50m, goalAfterJanuary.SavedAmount);
        Assert.Equal(450m, goalAfterJanuary.Remaining);
        Assert.Equal("contribution", goalAfterJanuary.Movements[0].Type);
        Assert.Equal(50m, goalAfterJanuary.Movements[0].Amount);

        var transactions = await ReadOkAsync<TransactionListDto>(
            await client.GetAsync("/api/transactions?from=2027-01-01&to=2027-01-31"));
        Assert.Equal(0m, transactions.TotalExpenses);
        Assert.Equal(0m, transactions.TotalIncome);
        var calendarJanuary = await ReadOkAsync<CalendarDto>(
            await client.GetAsync("/api/calendar?from=2027-01-01&to=2027-01-31"));
        var paidJanuary = Assert.Single(calendarJanuary.Events.Where(item => item.RecurringRuleId == rule.Id));
        Assert.True(paidJanuary.Paid);
        Assert.Equal(january.Id, paidJanuary.PaidTransactionId);

        // Next month (day 30 clamps to Feb 28) creates a new savings entry and goal contribution.
        var february = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2027-02-28",
            amount = 50m
        }));
        Assert.Equal("savings", february.Type);
        Assert.NotEqual(january.Id, february.Id);
        var savingsAfterFebruary = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(100m, savingsAfterFebruary.Balance);
        Assert.Equal(2, savingsAfterFebruary.Movements.Count);
        var goalAfterFebruary = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(100m, goalAfterFebruary.SavedAmount);

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/calendar/pay", new
            {
                recurringRuleId = rule.Id,
                occurrenceDate = "2027-01-30",
                amount = 50m
            }),
            HttpStatusCode.Conflict,
            "ALREADY_PAID");

        // Multiple active goals require an explicit goal and roll back the movement if missing.
        var secondGoal = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Emergencias",
            targetAmount = 300m
        }));
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/calendar/pay", new
            {
                recurringRuleId = rule.Id,
                occurrenceDate = "2027-03-30",
                amount = 50m
            }),
            HttpStatusCode.BadRequest,
            "GOAL_REQUIRED");
        Assert.Equal(100m, (await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"))).Balance);
        var march = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2027-03-30",
            amount = 50m,
            goalId = secondGoal.Id
        }));
        Assert.Equal("savings", march.Type);
        var goalsAfterMarch = await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals"));
        Assert.Equal(100m, Assert.Single(goalsAfterMarch.Where(item => item.Id == goal.Id)).SavedAmount);
        Assert.Equal(50m, Assert.Single(goalsAfterMarch.Where(item => item.Id == secondGoal.Id)).SavedAmount);
    }

    [Fact]
    public async Task Calendar_pay_savings_rule_reuses_existing_manual_savings_entry_without_duplicating()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var savingsCategory = await CreateCategoryAsync(client, "Ahorro", "expense");
        var rule = await CreateRuleAsync(client, "Ahorro Empresarial", "expense", 50m, savingsCategory.Id, days: [30]);

        // Mirrors production: a manual savings entry exists on the occurrence date with no goal link,
        // and the goal carries a manual contribution.
        var manualEntry = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/savings/entries", new
        {
            amount = 50m,
            date = "2027-01-30",
            note = "registro manual"
        }));
        Assert.Equal("savings", manualEntry.Type);
        var goal = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Ahorro Por Inercia",
            targetAmount = 500m
        }));
        await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync(
            $"/api/savings-goals/{goal.Id}/contributions",
            new { amount = 50m, date = "2027-01-30", note = "aporte manual" }));

        var paid = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2027-01-30",
            amount = 50m
        }));
        Assert.Equal(manualEntry.Id, paid.Id);
        Assert.Equal(rule.Id, paid.RecurringRuleId);
        Assert.Equal(new DateOnly(2027, 1, 30), paid.OccurrenceDate);

        var savingsAfterJanuary = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(50m, savingsAfterJanuary.Balance);
        Assert.Single(savingsAfterJanuary.Movements);
        var goalAfterJanuary = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(50m, goalAfterJanuary.SavedAmount);
        Assert.Single(goalAfterJanuary.Movements);
        var calendarJanuary = await ReadOkAsync<CalendarDto>(
            await client.GetAsync("/api/calendar?from=2027-01-01&to=2027-01-31"));
        var eventJanuary = Assert.Single(calendarJanuary.Events.Where(item => item.RecurringRuleId == rule.Id));
        Assert.True(eventJanuary.Paid);
        Assert.Equal(manualEntry.Id, eventJanuary.PaidTransactionId);

        // Next month has no existing manual entry, so a new savings movement and goal contribution are created.
        var february = await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2027-02-28",
            amount = 50m
        }));
        Assert.Equal("savings", february.Type);
        Assert.NotEqual(manualEntry.Id, february.Id);
        var savingsAfterFebruary = await ReadOkAsync<SavingsDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(100m, savingsAfterFebruary.Balance);
        Assert.Equal(2, savingsAfterFebruary.Movements.Count);
        var goalAfterFebruary = Assert.Single(await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals")));
        Assert.Equal(100m, goalAfterFebruary.SavedAmount);
    }

    [Fact]
    public async Task Calendar_pay_creates_expense_marks_paid_and_prevents_duplicates()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        var services = await CreateCategoryAsync(client, "Servicios", "expense");
        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 1000m);
        await ReadOkAsync<BudgetItemDto>(await client.PutAsJsonAsync("/api/budgets", new { month = "2026-12", categoryId = services.Id, amount = 100m }));
        var rule = await CreateRuleAsync(client, "Internet", "expense", 33m, services.Id, accountId: bank.Id, days: [24]);

        var before = await ReadOkAsync<CalendarDto>(await client.GetAsync("/api/calendar?from=2026-12-01&to=2026-12-31"));
        var eventBefore = Assert.Single(before.Events.Where(item => item.RecurringRuleId == rule.Id));
        Assert.False(eventBefore.Paid);
        Assert.Equal(new DateOnly(2026, 12, 24), eventBefore.Date);
        Assert.Equal(33m, eventBefore.Amount);

        var payResponse = await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2026-12-24",
            amount = 35m,
            fromAccountId = bank.Id
        });
        var movement = await ReadOkAsync<TransactionDto>(payResponse);
        Assert.Equal("expense", movement.Type);
        Assert.Equal(35m, movement.Amount);
        Assert.Equal(new DateOnly(2026, 12, 24), movement.Date);
        Assert.Equal(rule.Id, movement.RecurringRuleId);
        Assert.Equal(new DateOnly(2026, 12, 24), movement.OccurrenceDate);
        Assert.Equal("Servicios", movement.CategoryName);
        Assert.Equal("Internet", movement.Note);
        Assert.Equal("Banco", movement.FromAccountName);

        var accounts = await ReadOkAsync<List<AccountDto>>(await client.GetAsync("/api/accounts"));
        Assert.Equal(965m, Assert.Single(accounts.Where(account => account.Id == bank.Id)).Balance);
        var budgets = await ReadOkAsync<BudgetListDto>(await client.GetAsync("/api/budgets?month=2026-12"));
        Assert.Equal(35m, Assert.Single(budgets.Items).Spent);

        var after = await ReadOkAsync<CalendarDto>(await client.GetAsync("/api/calendar?from=2026-12-01&to=2026-12-31"));
        var eventAfter = Assert.Single(after.Events.Where(item => item.RecurringRuleId == rule.Id));
        Assert.True(eventAfter.Paid);
        Assert.Equal(movement.Id, eventAfter.PaidTransactionId);

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/calendar/pay", new
            {
                recurringRuleId = rule.Id,
                occurrenceDate = "2026-12-24",
                amount = 35m,
                fromAccountId = bank.Id
            }),
            HttpStatusCode.Conflict,
            "ALREADY_PAID");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/calendar/pay", new
            {
                recurringRuleId = rule.Id,
                occurrenceDate = "2026-12-25",
                amount = 35m,
                fromAccountId = bank.Id
            }),
            HttpStatusCode.BadRequest,
            "INVALID_OCCURRENCE");

        var update = await ReadOkAsync<TransactionDto>(await client.PutAsJsonAsync($"/api/transactions/{movement.Id}", new
        {
            type = "expense",
            amount = 40m,
            date = "2026-12-24",
            fromAccountId = bank.Id,
            categoryId = services.Id,
            note = "Internet pagado"
        }));
        Assert.Equal(40m, update.Amount);
        Assert.Equal(rule.Id, update.RecurringRuleId);
        var afterEdit = await ReadOkAsync<CalendarDto>(await client.GetAsync("/api/calendar?from=2026-12-01&to=2026-12-31"));
        Assert.True(Assert.Single(afterEdit.Events.Where(item => item.RecurringRuleId == rule.Id)).Paid);

        var delete = await client.DeleteAsync($"/api/transactions/{movement.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        var afterDelete = await ReadOkAsync<CalendarDto>(await client.GetAsync("/api/calendar?from=2026-12-01&to=2026-12-31"));
        Assert.False(Assert.Single(afterDelete.Events.Where(item => item.RecurringRuleId == rule.Id)).Paid);

        var payAgain = await client.PostAsJsonAsync("/api/calendar/pay", new
        {
            recurringRuleId = rule.Id,
            occurrenceDate = "2026-12-24",
            amount = 33m,
            fromAccountId = bank.Id
        });
        Assert.Equal(HttpStatusCode.Created, payAgain.StatusCode);
    }

    [Fact]
    public async Task Reports_summary_evolution_and_cards()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var food = await CreateCategoryAsync(client, "Comida", "expense");
        var transport = await CreateCategoryAsync(client, "Transporte", "expense");
        var salary = await CreateCategoryAsync(client, "Salario", "income");
        var bank = await CreateAccountAsync(client, "Banco", "bank", initialAmount: 1000m);
        var card = await CreateAccountAsync(client, "BAC", "card", initialAmount: 100m, creditLimit: 500m, cutoffDay: 20, dueDay: 16);
        await CreateAccountAsync(client, "Otra", "card");

        async Task<TransactionDto> AddTx(object payload) =>
            await ReadOkAsync<TransactionDto>(await client.PostAsJsonAsync("/api/transactions", payload));

        await AddTx(new { type = "expense", amount = 20m, date = "2026-11-10", fromAccountId = bank.Id, categoryId = food.Id });
        await AddTx(new { type = "income", amount = 100m, date = "2026-11-15", toAccountId = bank.Id, categoryId = salary.Id });
        await AddTx(new { type = "expense", amount = 30m, date = "2026-11-20", fromAccountId = card.Id, categoryId = food.Id });

        await AddTx(new { type = "expense", amount = 50m, date = "2026-12-05", fromAccountId = card.Id, categoryId = food.Id });
        await AddTx(new { type = "expense", amount = 10m, date = "2026-12-06", fromAccountId = bank.Id, categoryId = transport.Id });
        await AddTx(new { type = "income", amount = 200m, date = "2026-12-07", toAccountId = bank.Id, categoryId = salary.Id });
        await AddTx(new { type = "income", amount = 15m, date = "2026-12-08", toAccountId = card.Id, categoryId = salary.Id });
        await AddTx(new { type = "transfer", amount = 60m, date = "2026-12-09", fromAccountId = bank.Id, toAccountId = card.Id });
        await ReadOkAsync<AdjustAccountResultDto>(await client.PostAsJsonAsync($"/api/accounts/{bank.Id}/adjust", new { actualBalance = 900m, date = "2026-12-10" }));

        var summary = await ReadOkAsync<SummaryReportDto>(await client.GetAsync("/api/reports/summary?month=2026-12"));
        Assert.Equal("2026-12", summary.Month);
        Assert.Equal(60m, summary.TotalExpenses);
        Assert.Equal(215m, summary.TotalIncome);
        Assert.Equal(155m, summary.Net);
        Assert.Equal(50m, summary.TotalPreviousExpenses);
        Assert.Equal(2, summary.Categories.Count);
        Assert.Equal("Comida", summary.Categories[0].CategoryName);
        Assert.Equal(50m, summary.Categories[0].Amount);
        Assert.Equal(50m, summary.Categories[0].PreviousAmount);
        Assert.Equal(0m, summary.Categories[0].Variation);
        Assert.Equal("Transporte", summary.Categories[1].CategoryName);
        Assert.Equal(10m, summary.Categories[1].Amount);
        Assert.Equal(0m, summary.Categories[1].PreviousAmount);
        Assert.Equal(10m, summary.Categories[1].Variation);

        var evolution = await ReadOkAsync<EvolutionReportDto>(await client.GetAsync("/api/reports/evolution?to=2026-12&months=3"));
        Assert.Equal(3, evolution.Items.Count);
        Assert.Equal("2026-10", evolution.Items[0].Month);
        Assert.Equal(0m, evolution.Items[0].Expenses);
        Assert.Equal(50m, evolution.Items[1].Expenses);
        Assert.Equal(100m, evolution.Items[1].Income);
        Assert.Equal(50m, evolution.Items[1].Net);
        Assert.Equal(60m, evolution.Items[2].Expenses);
        Assert.Equal(215m, evolution.Items[2].Income);
        Assert.Equal(155m, evolution.Items[2].Net);
        await AssertErrorAsync(
            await client.GetAsync("/api/reports/evolution?to=2026-12&months=25"),
            HttpStatusCode.BadRequest,
            "INVALID_MONTHS");

        var cardsReport = await ReadOkAsync<CardsReportDto>(await client.GetAsync("/api/reports/cards?month=2026-12"));
        Assert.Equal(2, cardsReport.Items.Count);
        var bac = Assert.Single(cardsReport.Items.Where(item => item.AccountId == card.Id));
        Assert.Equal(105m, bac.Debt);
        Assert.Equal(395m, bac.AvailableCredit);
        Assert.Equal(50m, bac.Charges);
        Assert.Equal(60m, bac.Payments);
        var other = Assert.Single(cardsReport.Items.Where(item => item.Name == "Otra"));
        Assert.Equal(0m, other.Debt);
        Assert.Equal(0m, other.Charges);
        Assert.Equal(0m, other.Payments);
        Assert.Equal(105m, cardsReport.TotalDebt);
        Assert.Equal(500m, cardsReport.TotalCreditLimit);
        Assert.Equal(395m, cardsReport.TotalAvailableCredit);
        Assert.Equal(50m, cardsReport.TotalCharges);
        Assert.Equal(60m, cardsReport.TotalPayments);
    }

    [Fact]
    public async Task Savings_goals_track_contributions_withdrawals_and_archive()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var createResponse = await client.PostAsJsonAsync("/api/savings-goals", new
        {
            name = "Viaje",
            targetAmount = 500m,
            targetDate = "2027-06-30"
        });
        var goal = await ReadOkAsync<SavingsGoalDto>(createResponse);
        Assert.Equal(0m, goal.SavedAmount);
        Assert.Equal(500m, goal.Remaining);
        Assert.Equal(0m, goal.Progress);
        Assert.Empty(goal.Movements);

        var contribution = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync(
            $"/api/savings-goals/{goal.Id}/contributions",
            new { amount = 100m, date = "2026-12-01", note = "inicial" }));
        Assert.Equal(100m, contribution.SavedAmount);
        Assert.Equal(400m, contribution.Remaining);
        Assert.Equal(0.2m, contribution.Progress);
        Assert.Single(contribution.Movements);

        await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync(
            $"/api/savings-goals/{goal.Id}/contributions",
            new { amount = 50m, date = "2026-12-02" }));
        var withdrawal = await ReadOkAsync<SavingsGoalDto>(await client.PostAsJsonAsync(
            $"/api/savings-goals/{goal.Id}/withdrawals",
            new { amount = 40m, date = "2026-12-03", note = "retiro" }));
        Assert.Equal(110m, withdrawal.SavedAmount);
        Assert.Equal(390m, withdrawal.Remaining);
        Assert.Equal(3, withdrawal.Movements.Count);
        Assert.Equal("withdrawal", withdrawal.Movements[0].Type);

        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/savings-goals/{goal.Id}/withdrawals", new { amount = 200m }),
            HttpStatusCode.BadRequest,
            "INSUFFICIENT_GOAL_SAVINGS");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/savings-goals", new { name = "viaje", targetAmount = 100m }),
            HttpStatusCode.Conflict,
            "SAVINGS_GOAL_NAME_TAKEN");

        var updated = await ReadOkAsync<SavingsGoalDto>(await client.PutAsJsonAsync($"/api/savings-goals/{goal.Id}", new
        {
            name = "Viaje 2",
            targetAmount = 300m,
            targetDate = (string?)null
        }));
        Assert.Equal("Viaje 2", updated.Name);
        Assert.Equal(190m, updated.Remaining);

        var archive = await ReadOkAsync<SavingsGoalDto>(await client.PostAsync($"/api/savings-goals/{goal.Id}/archive", null));
        Assert.True(archive.IsArchived);
        var active = await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals"));
        Assert.Empty(active);
        var all = await ReadOkAsync<List<SavingsGoalDto>>(await client.GetAsync("/api/savings-goals?includeArchived=true"));
        Assert.Single(all);

        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/savings-goals/{goal.Id}/contributions", new { amount = 10m }),
            HttpStatusCode.BadRequest,
            "GOAL_ARCHIVED");

        var restore = await ReadOkAsync<SavingsGoalDto>(await client.PostAsync($"/api/savings-goals/{goal.Id}/restore", null));
        Assert.False(restore.IsArchived);

        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/savings-goals/{goal.Id}/contributions", new { amount = 0m }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/savings-goals", new { name = "", targetAmount = 10m }),
            HttpStatusCode.BadRequest,
            "INVALID_NAME");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/savings-goals", new { name = "Meta", targetAmount = 0m }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");

        var transactions = await ReadOkAsync<TransactionListDto>(await client.GetAsync("/api/transactions?from=2026-12-01&to=2026-12-31"));
        Assert.Empty(transactions.Items);
        var savings = await ReadOkAsync<SavingsDataDto>(await client.GetAsync("/api/savings"));
        Assert.Equal(0m, savings.Balance);
    }

    private sealed record SavingsDataDto(AccountDto Account, decimal Balance, List<TransactionDto> Movements);
}
