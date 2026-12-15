using ControlFinanzas.Api.Application.Calendar;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class CalendarEndpoints
{
    public static void MapCalendarEndpoints(this WebApplication app)
    {
        var rules = app.MapGroup("/api/recurring-rules").RequireAuthorization();
        rules.MapGet("", async (bool? includeArchived, RecurringRuleService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(includeArchived ?? false, cancellationToken)));
        rules.MapPost("", async (
            RecurringRuleRequest request,
            RecurringRuleService service,
            CancellationToken cancellationToken) =>
        {
            var rule = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/recurring-rules/{rule.Id}", rule);
        });
        rules.MapPut("/{id:guid}", async (
            Guid id,
            RecurringRuleRequest request,
            RecurringRuleService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));
        rules.MapPost("/{id:guid}/archive", async (
            Guid id,
            RecurringRuleService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, true, cancellationToken)));
        rules.MapPost("/{id:guid}/restore", async (
            Guid id,
            RecurringRuleService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, false, cancellationToken)));

        var calendar = app.MapGroup("/api/calendar").RequireAuthorization();
        calendar.MapGet("", async (
            DateOnly? from,
            DateOnly? to,
            CalendarService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetCalendarAsync(from, to, cancellationToken)));
        calendar.MapPost("/pay", async (
            PayCalendarRequest request,
            CalendarService service,
            CancellationToken cancellationToken) =>
        {
            var result = await service.PayOccurrenceAsync(request, cancellationToken);
            return Results.Created($"/api/transactions/{result.Movement.Id}", result.Movement);
        });
    }
}
