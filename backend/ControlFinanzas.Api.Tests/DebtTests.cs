using System.Net;
using System.Net.Http.Json;
using ControlFinanzas.Api.Application.Accounts;
using ControlFinanzas.Api.Application.Debts;

namespace ControlFinanzas.Api.Tests;

public sealed class DebtTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 15, 18, 0, 0, TimeSpan.Zero);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private static TestAppFactory NewFactory() =>
        new(timeProvider: new FixedTimeProvider(FixedUtc));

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

    [Fact]
    public void Debt_calculator_uses_simple_daily_interest_with_calendar_year_base()
    {
        Assert.Equal(
            59.84m,
            DebtCalculator.AccrueInterest(1000m, 36.5m, new DateOnly(2024, 1, 1), new DateOnly(2024, 3, 1)));
        Assert.Equal(
            10m,
            DebtCalculator.AccrueInterest(1000m, 36.5m, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 11)));
        Assert.Equal(0m, DebtCalculator.AccrueInterest(1000m, null, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1)));
        Assert.Equal(0m, DebtCalculator.AccrueInterest(0m, 36.5m, new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1)));
    }

    [Fact]
    public async Task Debt_payment_recalculates_with_legal_allocation_and_supports_edit_delete()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var debt = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "Préstamo prueba",
            kind = "normal",
            annualRate = 36.5m,
            balance = 1000m,
            balanceDate = "2026-11-01",
            monthlyPayment = 100m,
            dueDay = 15
        }));
        Assert.Equal(1000m, debt.CapitalBalance);
        Assert.Equal(44m, debt.AccruedInterest);
        Assert.Equal(1044m, debt.TotalBalance);
        Assert.Empty(debt.Payments);

        var addResult = await ReadOkAsync<DebtPaymentResultDto>(await client.PostAsJsonAsync(
            $"/api/debts/{debt.Id}/payments",
            new { amount = 130m, date = "2026-12-01", note = "abono extra" }));
        Assert.Equal(30m, addResult.Payment.InterestApplied);
        Assert.Equal(100m, addResult.Payment.CapitalApplied);
        Assert.Equal(0m, addResult.Payment.Unapplied);
        Assert.Equal(900m, addResult.Payment.CapitalAfter);
        Assert.Equal(0m, addResult.Payment.InterestAfter);
        Assert.Equal(900m, addResult.Debt.CapitalBalance);
        Assert.Equal(12.60m, addResult.Debt.AccruedInterest);
        Assert.Equal(912.60m, addResult.Debt.TotalBalance);
        Assert.Equal("abono extra", addResult.Payment.Note);

        var updated = await ReadOkAsync<DebtPaymentResultDto>(await client.PutAsJsonAsync(
            $"/api/debts/{debt.Id}/payments/{addResult.Payment.Id}",
            new { amount = 100m, date = "2026-12-01", note = "abono corregido" }));
        Assert.Equal(30m, updated.Payment.InterestApplied);
        Assert.Equal(70m, updated.Payment.CapitalApplied);
        Assert.Equal(930m, updated.Payment.CapitalAfter);
        Assert.Equal(943.02m, updated.Debt.TotalBalance);

        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/debts/{debt.Id}/payments", new { amount = 10m, date = "2026-10-31" }),
            HttpStatusCode.BadRequest,
            "INVALID_DATE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/debts/{debt.Id}/payments", new { amount = 10m, date = "2026-12-16" }),
            HttpStatusCode.BadRequest,
            "INVALID_DATE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync($"/api/debts/{debt.Id}/payments", new { amount = 2000m, date = "2026-12-01" }),
            HttpStatusCode.BadRequest,
            "PAYMENT_EXCEEDS_BALANCE");

        await AssertErrorAsync(
            await client.PutAsJsonAsync($"/api/debts/{debt.Id}", new
            {
                name = "Préstamo prueba",
                kind = "normal",
                annualRate = 36.5m,
                balance = 1000m,
                balanceDate = "2026-12-15",
                monthlyPayment = 100m,
                dueDay = 15
            }),
            HttpStatusCode.BadRequest,
            "INVALID_BALANCE_DATE");

        var afterDelete = await ReadOkAsync<DebtDto>(await client.DeleteAsync(
            $"/api/debts/{debt.Id}/payments/{addResult.Payment.Id}"));
        Assert.Empty(afterDelete.Payments);
        Assert.Equal(1000m, afterDelete.CapitalBalance);
        Assert.Equal(44m, afterDelete.AccruedInterest);
        Assert.Equal(1044m, afterDelete.TotalBalance);

        var listed = Assert.Single(await ReadOkAsync<List<DebtDto>>(await client.GetAsync("/api/debts")));
        Assert.Equal(1044m, listed.TotalBalance);
    }

    [Fact]
    public async Task Debts_support_extrafinanciamiento_pending_rate_and_validations()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var card = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "Niu",
            kind = "card",
            annualRate = (decimal?)null,
            balance = 500m,
            balanceDate = "2026-12-15",
            monthlyPayment = 0m,
            dueDay = 16
        }));
        Assert.Equal("card", card.Kind);
        Assert.Null(card.AnnualRate);
        Assert.Equal(500m, card.TotalBalance);

        var extra = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "BAC Extra",
            kind = "extrafinanciamiento",
            annualRate = 22.44m,
            balance = 400m,
            balanceDate = "2026-12-15",
            monthlyPayment = 153.30m,
            dueDay = 3
        }));
        Assert.Equal("extrafinanciamiento", extra.Kind);
        Assert.Equal(22.44m, extra.AnnualRate);
        Assert.Equal(400m, extra.TotalBalance);

        var payment = await ReadOkAsync<DebtPaymentResultDto>(await client.PostAsJsonAsync(
            $"/api/debts/{card.Id}/payments",
            new { amount = 100m, date = "2026-12-15" }));
        Assert.Equal(0m, payment.Payment.InterestApplied);
        Assert.Equal(100m, payment.Payment.CapitalApplied);
        Assert.Equal(400m, payment.Debt.TotalBalance);

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/debts", new
            {
                name = "Niu", kind = "card", balance = 10m, balanceDate = "2026-12-15", monthlyPayment = 0m, dueDay = 16
            }),
            HttpStatusCode.Conflict,
            "DEBT_NAME_TAKEN");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/debts", new
            {
                name = "Tasa alta", kind = "normal", annualRate = 1001m, balance = 10m,
                balanceDate = "2026-12-15", monthlyPayment = 10m, dueDay = 1
            }),
            HttpStatusCode.BadRequest,
            "INVALID_RATE");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/debts", new
            {
                name = "Día malo", kind = "normal", annualRate = 10m, balance = 10m,
                balanceDate = "2026-12-15", monthlyPayment = 10m, dueDay = 32
            }),
            HttpStatusCode.BadRequest,
            "INVALID_DUE_DAY");
        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/debts", new
            {
                name = "Tipo malo", kind = "otro", balance = 10m, balanceDate = "2026-12-15",
                monthlyPayment = 10m, dueDay = 1
            }),
            HttpStatusCode.BadRequest,
            "INVALID_DEBT_KIND");
    }

    [Fact]
    public async Task Import_cards_creates_linked_profiles_without_duplicates()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        await CreateAccountAsync(client, "Banco", "bank", initialAmount: 1000m);
        var bac = await CreateAccountAsync(
            client,
            "BAC",
            "card",
            initialAmount: 100m,
            creditLimit: 500m,
            cutoffDay: 3,
            dueDay: 25);
        await CreateAccountAsync(
            client,
            "Sin deuda",
            "card",
            initialAmount: 0m,
            creditLimit: 500m,
            cutoffDay: 5,
            dueDay: 10);

        var imported = await ReadOkAsync<ImportCardsResultDto>(
            await client.PostAsync("/api/debts/import-cards", null));
        Assert.Equal(1, imported.Imported);
        var importedDebt = Assert.Single(imported.Debts);
        Assert.Equal("BAC", importedDebt.Name);
        Assert.Equal("card", importedDebt.Kind);
        Assert.Null(importedDebt.AnnualRate);
        Assert.Equal(100m, importedDebt.Balance);
        Assert.Equal(0m, importedDebt.MonthlyPayment);
        Assert.Equal(25, importedDebt.DueDay);
        Assert.Equal(bac.Id, importedDebt.AccountId);

        var secondImport = await ReadOkAsync<ImportCardsResultDto>(
            await client.PostAsync("/api/debts/import-cards", null));
        Assert.Equal(0, secondImport.Imported);
        Assert.Single(secondImport.Debts);
    }

    [Fact]
    public async Task Snowball_analysis_orders_by_balance_and_projects_extra_monthly_payment()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var small = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "A", kind = "normal", annualRate = 0m, balance = 100m,
            balanceDate = "2026-12-15", monthlyPayment = 50m, dueDay = 1
        }));
        var big = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "B", kind = "extrafinanciamiento", annualRate = 0m, balance = 300m,
            balanceDate = "2026-12-15", monthlyPayment = 100m, dueDay = 1
        }));
        var card = await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "Tarjeta ruleteo", kind = "card", annualRate = 0m, balance = 50m,
            balanceDate = "2026-12-15", monthlyPayment = 10m, dueDay = 20
        }));

        var baseline = await ReadOkAsync<DebtAnalysisDto>(
            await client.GetAsync("/api/debts/analysis?extraMonthly=0"));
        Assert.Equal([small.Id, big.Id], baseline.Snowball.Select(item => item.Id).ToArray());
        Assert.DoesNotContain(baseline.Snowball, item => item.Id == card.Id);
        Assert.Equal([1, 2], baseline.Snowball.Select(item => item.Rank).ToArray());
        Assert.Equal(400m, baseline.TotalBalance);
        Assert.Equal(150m, baseline.TotalMonthlyPayment);
        Assert.Equal(3, baseline.Projection.Months);
        Assert.Equal(new DateOnly(2027, 3, 1), baseline.Projection.PayoffDate);
        Assert.Equal(0m, baseline.Projection.TotalInterest);
        Assert.False(baseline.Projection.NonAmortizing);

        var withExtra = await ReadOkAsync<DebtAnalysisDto>(
            await client.GetAsync("/api/debts/analysis?extraMonthly=100"));
        Assert.Equal(2, withExtra.Projection.Months);
        Assert.Equal(new DateOnly(2027, 2, 1), withExtra.Projection.PayoffDate);
        Assert.Equal(1, withExtra.Snowball[0].PayoffMonth);
        Assert.Equal(2, withExtra.Snowball[1].PayoffMonth);
        Assert.Equal(400m, withExtra.Projection.TotalPaid);
        Assert.Equal(3, withExtra.Baseline.Months);

        await AssertErrorAsync(
            await client.GetAsync("/api/debts/analysis?extraMonthly=-1"),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");
    }

    [Fact]
    public async Task Snowball_analysis_flags_non_amortizing_when_payment_does_not_cover_interest()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();
        await ReadOkAsync<DebtDto>(await client.PostAsJsonAsync("/api/debts", new
        {
            name = "Interés alto", kind = "normal", annualRate = 365m, balance = 1000m,
            balanceDate = "2026-12-15", monthlyPayment = 10m, dueDay = 1
        }));

        var analysis = await ReadOkAsync<DebtAnalysisDto>(
            await client.GetAsync("/api/debts/analysis"));
        Assert.True(analysis.Projection.NonAmortizing);
        Assert.Null(analysis.Projection.PayoffDate);
        Assert.True(analysis.Baseline.NonAmortizing);
    }
}
