using DocumentIntelligence.Api.Contracts;
using DocumentIntelligence.Application.Categories;

namespace DocumentIntelligence.Api.Endpoints;

/// <summary>Categories screen (CAT-1–CAT-4). The built-in "Other" category cannot be deleted.</summary>
internal static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var categories = app.MapGroup("/api/categories").WithTags("Categories");

        categories.MapGet("/", async (CategoryService service, CancellationToken ct) =>
            TypedResults.Ok((await service.ListAsync(ct)).Select(c => c.ToContract()).ToList()))
            .WithName("ListCategories");
        categories.MapGet("/{id:guid}", async (Guid id, CategoryService service, CancellationToken ct) =>
            TypedResults.Ok((await service.GetAsync(id, ct)).ToContract()))
            .WithName("GetCategory");
        categories.MapPost("/", async (CategoryRequest request, CategoryService service, CancellationToken ct) =>
        {
            var created = await service.CreateAsync(request.ToInput(), ct);
            return TypedResults.Created($"/api/categories/{created.Id}", created.ToContract());
        })
            .WithName("CreateCategory");
        categories.MapPut("/{id:guid}", async (Guid id, CategoryRequest request, CategoryService service, CancellationToken ct) =>
            TypedResults.Ok((await service.UpdateAsync(id, request.ToInput(), ct)).ToContract()))
            .WithName("UpdateCategory");
        categories.MapDelete("/{id:guid}", async (Guid id, CategoryService service, CancellationToken ct) =>
        {
            await service.DeleteAsync(id, ct);
            return TypedResults.NoContent();
        })
            .WithName("DeleteCategory");

        return app;
    }
}
