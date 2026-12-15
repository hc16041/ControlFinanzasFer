using ControlFinanzas.Api.Application.Accounts;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class AccountsEndpoints
{
    public static void MapAccountEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/accounts").RequireAuthorization();

        group.MapGet("", async (bool? includeArchived, AccountService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(includeArchived ?? false, cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, AccountService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.GetAsync(id, cancellationToken)));

        group.MapPost("", async (
            CreateAccountRequest request,
            AccountService service,
            CancellationToken cancellationToken) =>
        {
            var account = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/accounts/{account.Id}", account);
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateAccountRequest request,
            AccountService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));

        group.MapPost("/{id:guid}/archive", async (
            Guid id,
            AccountService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, true, cancellationToken)));

        group.MapPost("/{id:guid}/restore", async (
            Guid id,
            AccountService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, false, cancellationToken)));

        group.MapPost("/{id:guid}/adjust", async (
            Guid id,
            AdjustAccountRequest request,
            AccountService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.AdjustBalanceAsync(id, request, cancellationToken)));
    }
}
