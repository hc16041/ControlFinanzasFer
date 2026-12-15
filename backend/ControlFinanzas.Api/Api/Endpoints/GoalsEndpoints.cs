using ControlFinanzas.Api.Application.Goals;
using ControlFinanzas.Api.Domain.Entities;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class GoalsEndpoints
{
    public static void MapGoalEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/savings-goals").RequireAuthorization();
        group.MapGet("", async (bool? includeArchived, SavingsGoalService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(includeArchived ?? false, cancellationToken)));
        group.MapPost("", async (
            SaveSavingsGoalRequest request,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
        {
            var goal = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/savings-goals/{goal.Id}", goal);
        });
        group.MapPut("/{id:guid}", async (
            Guid id,
            SaveSavingsGoalRequest request,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));
        group.MapPost("/{id:guid}/archive", async (
            Guid id,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, true, cancellationToken)));
        group.MapPost("/{id:guid}/restore", async (
            Guid id,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, false, cancellationToken)));
        group.MapPost("/{id:guid}/contributions", async (
            Guid id,
            SavingsGoalAmountRequest request,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.AddMovementAsync(id, SavingsGoalMovementType.Contribution, request, cancellationToken)));
        group.MapPost("/{id:guid}/withdrawals", async (
            Guid id,
            SavingsGoalAmountRequest request,
            SavingsGoalService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.AddMovementAsync(id, SavingsGoalMovementType.Withdrawal, request, cancellationToken)));
    }
}
