namespace ControlFinanzas.Api.Application.Categories;

public sealed record CategoryDto(Guid Id, string Name, string Kind, bool IsArchived);

public sealed record CreateCategoryRequest(string? Name, string? Kind);

public sealed record UpdateCategoryRequest(string? Name);
