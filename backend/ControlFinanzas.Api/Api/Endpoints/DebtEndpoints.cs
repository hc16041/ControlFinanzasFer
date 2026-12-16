using ControlFinanzas.Api.Application.Debts;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class DebtEndpoints
{
    public static void MapDebtEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/debts").RequireAuthorization();
        group.MapGet("", async (bool? includeArchived, DebtService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(includeArchived ?? false, cancellationToken)));
        group.MapGet("/analysis", async (decimal? extraMonthly, DebtService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.GetAnalysisAsync(extraMonthly, cancellationToken)));
        group.MapPost("", async (
            SaveDebtRequest request,
            DebtService service,
            CancellationToken cancellationToken) =>
        {
            var debt = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/debts/{debt.Id}", debt);
        });
        group.MapPost("/import-cards", async (DebtService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ImportCardsAsync(cancellationToken)));
        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveDebtRequest request,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));
        group.MapPost("/{id:guid}/archive", async (
            Guid id,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, true, cancellationToken)));
        group.MapPost("/{id:guid}/restore", async (
            Guid id,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, false, cancellationToken)));
        group.MapPost("/{id:guid}/payments", async (
            Guid id,
            DebtPaymentRequest request,
            DebtService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.AddPaymentAsync(id, request, cancellationToken);
            return Results.Created($"/api/debts/{id}/payments/{result.Payment.Id}", result);
        });
        group.MapPut("/{id:guid}/payments/{paymentId:guid}", async (
            Guid id,
            Guid paymentId,
            DebtPaymentRequest request,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdatePaymentAsync(id, paymentId, request, cancellationToken)));
        group.MapDelete("/{id:guid}/payments/{paymentId:guid}", async (
            Guid id,
            Guid paymentId,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.DeletePaymentAsync(id, paymentId, cancellationToken)));
        group.MapPost("/{id:guid}/adjustments", async (
            Guid id,
            DebtAdjustmentRequest request,
            DebtService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.AddAdjustmentAsync(id, request, cancellationToken);
            return Results.Created($"/api/debts/{id}/adjustments/{result.Adjustment.Id}", result);
        });
        group.MapDelete("/{id:guid}/adjustments/{adjustmentId:guid}", async (
            Guid id,
            Guid adjustmentId,
            DebtService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.DeleteAdjustmentAsync(id, adjustmentId, cancellationToken)));
    }
}
