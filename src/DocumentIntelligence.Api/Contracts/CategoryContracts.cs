using DocumentIntelligence.Application.Categories;

namespace DocumentIntelligence.Api.Contracts;

public sealed record CategoryResponse(Guid Id, string Name, IReadOnlyList<string> Keywords, bool IsBuiltIn, int DocumentCount);

/// <summary>Body of POST and PUT /api/categories. Keywords are optional.</summary>
public sealed record CategoryRequest(string? Name, IReadOnlyList<string>? Keywords);

internal static class CategoryMapping
{
    public static CategoryResponse ToContract(this CategoryView c) =>
        new(c.Id, c.Name, c.Keywords, c.IsBuiltIn, c.DocumentCount);

    public static CategoryInput ToInput(this CategoryRequest request) => new(request.Name, request.Keywords);
}
