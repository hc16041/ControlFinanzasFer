using ControlFinanzas.Api.Application.Reports;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class ReportsEndpoints
{
    public static void MapReportEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/reports").RequireAuthorization();
        group.MapGet("/summary", async (
            string? month,
            ReportService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetSummaryAsync(month, cancellationToken)));
        group.MapGet("/evolution", async (
            string? to,
            int? months,
            ReportService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetEvolutionAsync(to, months, cancellationToken)));
        group.MapGet("/cards", async (
            string? month,
            ReportService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.GetCardsReportAsync(month, cancellationToken)));
    }
}
