using ControlFinanzas.Api.Application.Savings;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class SavingsEndpoints
{
    public static void MapSavingsEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/savings").RequireAuthorization();

        group.MapGet("", async (SavingsService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.GetAsync(cancellationToken)));

        group.MapPost("/entries", async (
            SavingsEntryRequest request,
            SavingsService service,
            CancellationToken cancellationToken) =>
        {
            var movement = await service.AddEntryAsync(request, cancellationToken);
            return Results.Created($"/api/transactions/{movement.Id}", movement);
        });

        group.MapPost("/withdrawals", async (
            SavingsWithdrawalRequest request,
            SavingsService service,
            CancellationToken cancellationToken) =>
        {
            var movement = await service.WithdrawAsync(request, cancellationToken);
            return Results.Created($"/api/transactions/{movement.Id}", movement);
        });
    }
}
