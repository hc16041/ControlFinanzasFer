using System.Net;
using System.Net.Http.Json;
using ControlFinanzas.Api.Application.Purchases;

namespace ControlFinanzas.Api.Tests;

public sealed class PurchaseTests
{
    private static readonly DateTimeOffset FixedUtc = new(2026, 12, 19, 18, 0, 0, TimeSpan.Zero);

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

    [Fact]
    public async Task Register_purchase_accumulates_caps_and_lists_by_month()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var niuResponse = await client.PostAsJsonAsync("/api/purchases", new
        {
            cardId = "niu",
            category = "online",
            amount = 200m,
            returnRate = 5m,
            savings = 10m,
            countsTowardCap = true,
            date = "2026-12-10",
            note = "compra online"
        });
        Assert.Equal(HttpStatusCode.Created, niuResponse.StatusCode);
        var niuPurchase = await ReadOkAsync<PurchaseDto>(niuResponse);
        Assert.Equal("Niu de crédito", niuPurchase.CardName);
        Assert.Equal(10m, niuPurchase.Savings);
        Assert.Equal(10m, niuPurchase.CapAmount);
        Assert.True(niuPurchase.CountsTowardCap);
        Assert.Equal(new DateOnly(2026, 12, 10), niuPurchase.Date);

        var emmaPromoResponse = await client.PostAsJsonAsync("/api/purchases", new
        {
            cardId = "emma",
            category = "supermercado",
            amount = 100m,
            returnRate = 20m,
            savings = 20m,
            countsTowardCap = false,
            date = "2026-12-20"
        });
        Assert.Equal(HttpStatusCode.Created, emmaPromoResponse.StatusCode);
        var emmaPromo = await ReadOkAsync<PurchaseDto>(emmaPromoResponse);
        Assert.Equal(20m, emmaPromo.Savings);
        Assert.Equal(0m, emmaPromo.CapAmount);
        Assert.False(emmaPromo.CountsTowardCap);

        var december = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2026-12"));
        Assert.Equal("2026-12", december.Month);
        Assert.Equal(2, december.Purchases.Count);
        Assert.Equal(3, december.Caps.Count);

        var niuCap = Assert.Single(december.Caps.Where(cap => cap.CardId == "niu"));
        Assert.Equal(10m, niuCap.Accumulated);
        Assert.Equal(35m, niuCap.Limit);
        Assert.Equal(25m, niuCap.Remaining);
        Assert.False(niuCap.Topped);

        var bacCap = Assert.Single(december.Caps.Where(cap => cap.CardId == "bac"));
        Assert.Equal(0m, bacCap.Accumulated);
        Assert.Equal(35m, bacCap.Limit);

        var emmaCap = Assert.Single(december.Caps.Where(cap => cap.CardId == "emma"));
        Assert.Equal(0m, emmaCap.Accumulated);
        Assert.Equal(20m, emmaCap.Limit);

        var january = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2027-01"));
        Assert.Empty(january.Purchases);
        Assert.All(january.Caps, cap => Assert.Equal(0m, cap.Accumulated));
    }

    [Fact]
    public async Task Register_clamps_cashback_to_remaining_cap()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        var first = await client.PostAsJsonAsync("/api/purchases", new
        {
            cardId = "niu",
            category = "online",
            amount = 680m,
            returnRate = 5m,
            savings = 34m,
            countsTowardCap = true,
            date = "2026-12-10"
        });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);

        var secondResponse = await client.PostAsJsonAsync("/api/purchases", new
        {
            cardId = "niu",
            category = "online",
            amount = 100m,
            returnRate = 5m,
            savings = 5m,
            countsTowardCap = true,
            date = "2026-12-11"
        });
        var second = await ReadOkAsync<PurchaseDto>(secondResponse);
        Assert.Equal(1m, second.Savings);
        Assert.Equal(1m, second.CapAmount);

        var list = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2026-12"));
        var niuCap = Assert.Single(list.Caps.Where(cap => cap.CardId == "niu"));
        Assert.Equal(35m, niuCap.Accumulated);
        Assert.Equal(0m, niuCap.Remaining);
        Assert.True(niuCap.Topped);
    }

    [Fact]
    public async Task Delete_and_reset_month_only_affect_selected_month()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        async Task<PurchaseDto> RegisterAsync(string date, string cardId)
        {
            var response = await client.PostAsJsonAsync("/api/purchases", new
            {
                cardId,
                category = "otros",
                amount = 100m,
                returnRate = 2m,
                savings = 2m,
                countsTowardCap = true,
                date
            });
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            return await ReadOkAsync<PurchaseDto>(response);
        }

        var decemberFirst = await RegisterAsync("2026-12-05", "emma");
        await RegisterAsync("2026-12-06", "emma");
        await RegisterAsync("2027-01-03", "emma");

        var deleteResponse = await client.DeleteAsync($"/api/purchases/{decemberFirst.Id}");
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);

        var decemberAfterDelete = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2026-12"));
        Assert.Single(decemberAfterDelete.Purchases);
        Assert.Equal(2m, Assert.Single(decemberAfterDelete.Caps.Where(cap => cap.CardId == "emma")).Accumulated);

        var resetResponse = await client.PostAsJsonAsync("/api/purchases/reset", new { month = "2026-12" });
        var reset = await ReadOkAsync<ResetMonthResultDto>(resetResponse);
        Assert.Equal(1, reset.Deleted);

        var decemberAfterReset = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2026-12"));
        Assert.Empty(decemberAfterReset.Purchases);
        Assert.Equal(0m, Assert.Single(decemberAfterReset.Caps.Where(cap => cap.CardId == "emma")).Accumulated);

        var january = await ReadOkAsync<PurchaseListDto>(
            await client.GetAsync("/api/purchases?month=2027-01"));
        Assert.Single(january.Purchases);
        Assert.Equal(2m, Assert.Single(january.Caps.Where(cap => cap.CardId == "emma")).Accumulated);
    }

    [Fact]
    public async Task Register_validates_input()
    {
        using var factory = NewFactory();
        using var client = await factory.CreateAuthenticatedClientAsync();

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new
            {
                cardId = "niu",
                category = "online",
                amount = 0m,
                returnRate = 5m,
                savings = 0m,
                countsTowardCap = true,
                date = "2026-12-10"
            }),
            HttpStatusCode.BadRequest,
            "INVALID_AMOUNT");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new
            {
                cardId = "amex",
                category = "online",
                amount = 10m,
                returnRate = 5m,
                savings = 0.5m,
                countsTowardCap = true,
                date = "2026-12-10"
            }),
            HttpStatusCode.BadRequest,
            "INVALID_CARD");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new
            {
                cardId = "niu",
                category = "online",
                amount = 10m,
                returnRate = 5m,
                savings = -1m,
                countsTowardCap = true,
                date = "2026-12-10"
            }),
            HttpStatusCode.BadRequest,
            "INVALID_SAVINGS");

        await AssertErrorAsync(
            await client.PostAsJsonAsync("/api/purchases", new
            {
                cardId = "niu",
                category = "online",
                amount = 10m,
                returnRate = 150m,
                savings = 0.5m,
                countsTowardCap = true,
                date = "2026-12-10"
            }),
            HttpStatusCode.BadRequest,
            "INVALID_RETURN_RATE");

        await AssertErrorAsync(
            await client.GetAsync("/api/purchases?month=2026-13"),
            HttpStatusCode.BadRequest,
            "INVALID_MONTH");
    }

    [Fact]
    public async Task Purchases_require_authentication()
    {
        using var factory = NewFactory();
        using var client = factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        var response = await client.GetAsync("/api/purchases?month=2026-12");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
