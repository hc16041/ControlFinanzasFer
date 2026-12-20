using ControlFinanzas.Api.Application.Purchases;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class PurchasesEndpoints
{
    public static void MapPurchaseEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/purchases").RequireAuthorization();

        group.MapGet("", async (
            string? month,
            PurchaseService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(month, cancellationToken)));

        group.MapPost("", async (
            RegisterPurchaseRequest request,
            PurchaseService service,
            CancellationToken cancellationToken) =>
        {
            var purchase = await service.RegisterAsync(request, cancellationToken);
            return Results.Created($"/api/purchases/{purchase.Id}", purchase);
        });

        group.MapDelete("/{id:guid}", async (
            Guid id,
            PurchaseService service,
            CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/reset", async (
            ResetMonthRequest request,
            PurchaseService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ResetMonthAsync(request.Month, cancellationToken)));
    }
}
