using ControlFinanzas.Api.Application.Common;
using ControlFinanzas.Api.Domain.Entities;
using ControlFinanzas.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ControlFinanzas.Api.Application.Categories;

public sealed class CategoryService(AppDbContext db, IClock clock)
{
    public async Task<IReadOnlyList<CategoryDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken)
    {
        var query = db.Categories.AsNoTracking().AsQueryable();
        if (!includeArchived)
        {
            query = query.Where(category => !category.IsArchived);
        }

        var categories = await query
            .OrderBy(category => category.Kind)
            .ThenBy(category => category.Name)
            .ToListAsync(cancellationToken);
        return categories.Select(Map).ToList();
    }

    public async Task<CategoryDto> CreateAsync(CreateCategoryRequest request, CancellationToken cancellationToken)
    {
        var name = InputText.RequireName(request.Name);
        var kind = EnumText.ParseCategoryKind(request.Kind);
        await EnsureUniqueNameAsync(name, kind, null, cancellationToken);

        var category = new Category
        {
            Id = Guid.NewGuid(),
            Name = name,
            Kind = kind,
            CreatedAtUtc = clock.UtcNow
        };
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);
        return Map(category);
    }

    public async Task<CategoryDto> UpdateAsync(Guid id, UpdateCategoryRequest request, CancellationToken cancellationToken)
    {
        var category = await db.Categories.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La categoría no existe.");
        var name = InputText.RequireName(request.Name);
        await EnsureUniqueNameAsync(name, category.Kind, category.Id, cancellationToken);
        category.Name = name;
        await db.SaveChangesAsync(cancellationToken);
        return Map(category);
    }

    public async Task<CategoryDto> SetArchivedAsync(Guid id, bool archived, CancellationToken cancellationToken)
    {
        var category = await db.Categories.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw AppException.NotFound("La categoría no existe.");
        category.IsArchived = archived;
        await db.SaveChangesAsync(cancellationToken);
        return Map(category);
    }

    private async Task EnsureUniqueNameAsync(string name, CategoryKind kind, Guid? excludeId, CancellationToken cancellationToken)
    {
        var names = await db.Categories.AsNoTracking()
            .Where(category => category.Kind == kind && (excludeId == null || category.Id != excludeId))
            .Select(category => category.Name)
            .ToListAsync(cancellationToken);
        if (names.Any(existing => string.Equals(existing.Trim(), name, StringComparison.OrdinalIgnoreCase)))
        {
            throw AppException.Conflict("CATEGORY_NAME_TAKEN", "Ya existe una categoría con ese nombre.");
        }
    }

    private static CategoryDto Map(Category category) =>
        new(category.Id, category.Name, EnumText.ToApi(category.Kind), category.IsArchived);
}
