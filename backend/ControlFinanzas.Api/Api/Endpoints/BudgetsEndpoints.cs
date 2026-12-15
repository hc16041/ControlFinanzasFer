using ControlFinanzas.Api.Application.Budgets;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class BudgetsEndpoints
{
    public static void MapBudgetEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/budgets").RequireAuthorization();

        group.MapGet("", async (string? month, BudgetService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(month, cancellationToken)));

        group.MapPut("", async (
            SaveBudgetRequest request,
            BudgetService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpsertAsync(request, cancellationToken)));

        group.MapDelete("/{id:guid}", async (
            Guid id,
            BudgetService service,
            CancellationToken cancellationToken) =>
        {
            await service.DeleteAsync(id, cancellationToken);
            return Results.NoContent();
        });

        group.MapPost("/copy-previous", async (
            CopyPreviousBudgetRequest request,
            BudgetService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.CopyPreviousAsync(request, cancellationToken)));
    }
}
