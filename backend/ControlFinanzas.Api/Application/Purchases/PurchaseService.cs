using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Purchases;

public sealed class PurchaseService(AppDbContext db, IClock clock)
{
    public async Task<PurchaseListDto> ListAsync(string? monthText, CancellationToken cancellationToken)
    {
        var month = ResolveMonth(monthText);
        var from = month;
        var to = month.AddMonths(1).AddDays(-1);

        var purchases = await db.CardPurchases.AsNoTracking()
            .Where(purchase => purchase.Date >= from && purchase.Date <= to)
            .ToListAsync(cancellationToken);
        purchases = purchases
            .OrderByDescending(purchase => purchase.Date)
            .ThenByDescending(purchase => purchase.CreatedAtUtc)
            .ToList();

        var caps = CardCatalog.CapCardIds.Select(cardId =>
        {
            var card = CardCatalog.RequireCard(cardId);
            var limit = card.CashbackLimit!.Value;
            var accumulated = Money.Normalize(purchases
                .Where(purchase => purchase.CardId == cardId)
                .Sum(purchase => purchase.CapAmount));
            if (accumulated > limit)
            {
                accumulated = limit;
            }

            var remaining = Money.Normalize(Math.Max(0m, limit - accumulated));
            return new CardCapDto(card.Id, card.Name, accumulated, limit, remaining, remaining <= 0m);
        }).ToList();

        return new PurchaseListDto(
            MonthText.Format(month),
            purchases.Select(Map).ToList(),
            caps);
    }

    public async Task<PurchaseDto> RegisterAsync(RegisterPurchaseRequest request, CancellationToken cancellationToken)
    {
        var card = CardCatalog.RequireCard(request.CardId);
        var category = CardCatalog.RequireCategory(request.Category);
        var amount = Money.RequirePositive(request.Amount);

        if (request.ReturnRate is null)
        {
            throw AppException.BadRequest("INVALID_RETURN_RATE", "El porcentaje de retorno es obligatorio.");
        }

        var returnRate = Money.Normalize(request.ReturnRate.Value);
        if (returnRate < 0m || returnRate > 100m)
        {
            throw AppException.BadRequest("INVALID_RETURN_RATE", "El porcentaje de retorno debe estar entre 0 y 100.");
        }

        if (request.Savings is null)
        {
            throw AppException.BadRequest("INVALID_SAVINGS", "El ahorro estimado es obligatorio.");
        }

        var savings = Money.Normalize(request.Savings.Value);
        if (savings < 0m)
        {
            throw AppException.BadRequest("INVALID_SAVINGS", "El ahorro estimado no puede ser negativo.");
        }

        if (savings > amount)
        {
            throw AppException.BadRequest("INVALID_SAVINGS", "El ahorro estimado no puede superar el monto de la compra.");
        }

        var date = request.Date ?? clock.Today;
        var note = InputText.NormalizeNote(request.Note);
        var countsTowardCap = (request.CountsTowardCap ?? false) && card.CashbackLimit is not null;
        var capAmount = 0m;

        if (countsTowardCap && card.CashbackLimit is decimal limit)
        {
            var month = new DateOnly(date.Year, date.Month, 1);
            var from = month;
            var to = month.AddMonths(1).AddDays(-1);
            var accumulated = await db.CardPurchases
                .Where(purchase => purchase.CardId == card.Id && purchase.Date >= from && purchase.Date <= to)
                .SumAsync(purchase => purchase.CapAmount, cancellationToken);
            var remaining = Money.Normalize(Math.Max(0m, limit - accumulated));
            capAmount = Money.Normalize(Math.Min(savings, remaining));
            savings = capAmount;
        }
        else
        {
            countsTowardCap = false;
        }

        var entity = new CardPurchase
        {
            Id = Guid.NewGuid(),
            CardId = card.Id,
            Category = category,
            Amount = amount,
            ReturnRate = returnRate,
            Savings = savings,
            CapAmount = capAmount,
            CountsTowardCap = countsTowardCap,
            Date = date,
            Note = note,
            CreatedAtUtc = clock.UtcNow
        };
        db.CardPurchases.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return Map(entity);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var purchase = await db.CardPurchases.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La compra registrada no existe.");
        db.CardPurchases.Remove(purchase);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<ResetMonthResultDto> ResetMonthAsync(string? monthText, CancellationToken cancellationToken)
    {
        var month = ResolveMonth(monthText);
        var from = month;
        var to = month.AddMonths(1).AddDays(-1);
        var deleted = await db.CardPurchases
            .Where(purchase => purchase.Date >= from && purchase.Date <= to)
            .ExecuteDeleteAsync(cancellationToken);
        return new ResetMonthResultDto(deleted);
    }

    private DateOnly ResolveMonth(string? monthText) =>
        string.IsNullOrWhiteSpace(monthText)
            ? MonthText.Current(clock)
            : MonthText.Parse(monthText);

    private static PurchaseDto Map(CardPurchase purchase) => new(
        purchase.Id,
        purchase.CardId,
        CardCatalog.CardName(purchase.CardId),
        purchase.Category,
        purchase.Amount,
        purchase.ReturnRate,
        purchase.Savings,
        purchase.CapAmount,
        purchase.CountsTowardCap,
        purchase.Date,
        purchase.Note,
        purchase.CreatedAtUtc);
}
