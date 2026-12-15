using ControlFinanzas.Api.Application.Categories;

namespace ControlFinanzas.Api.Api.Endpoints;

public static class CategoriesEndpoints
{
    public static void MapCategoryEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/categories").RequireAuthorization();

        group.MapGet("", async (bool? includeArchived, CategoryService service, CancellationToken cancellationToken) =>
            Results.Ok(await service.ListAsync(includeArchived ?? false, cancellationToken)));

        group.MapPost("", async (
            CreateCategoryRequest request,
            CategoryService service,
            CancellationToken cancellationToken) =>
        {
            var category = await service.CreateAsync(request, cancellationToken);
            return Results.Created($"/api/categories/{category.Id}", category);
        });

        group.MapPut("/{id:guid}", async (
            Guid id,
            UpdateCategoryRequest request,
            CategoryService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.UpdateAsync(id, request, cancellationToken)));

        group.MapPost("/{id:guid}/archive", async (
            Guid id,
            CategoryService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, true, cancellationToken)));

        group.MapPost("/{id:guid}/restore", async (
            Guid id,
            CategoryService service,
            CancellationToken cancellationToken) =>
            Results.Ok(await service.SetArchivedAsync(id, false, cancellationToken)));
    }
}
