using ControlFinanzas.Api.Application.Transactions;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class TransactionsEndpoints
{
    public static void MapTransactionEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/transactions").RequireAuthorization();

        group.MapGet("", async (
            DateOnly? from,
            DateOnly? to,
            Guid? accountId,
            Guid? categoryId,
            string? type,
            TransactionService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(from, to, accountId, categoryId, type, cancellationToken)));

        group.MapPost("", async (
            TransactionRequest request,
            TransactionService service,
            CancellationToken cancellationToken) =>
        {
            var movement = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/transactions/{movement.Id}", movement);
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            TransactionRequest request,
            TransactionService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));

        group.MapDelete("/{id:guid}", async (
            Guid id,
            TransactionService service,
            CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return Results.NoContent();
        });
    }
}
