using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Application.Documents;
using DocumentIntelligence.Domain;
using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.Application.Categories;

public sealed record CategoryView(Guid Id, string Name, IReadOnlyList<string> Keywords, bool IsBuiltIn, int DocumentCount);

/// <summary>Name and keywords as entered in the Categories screen (CAT-2, CAT-3).</summary>
public sealed record CategoryInput(string? Name, IReadOnlyList<string>? Keywords);

/// <summary>Use cases of the Categories screen (CAT-1–CAT-4).</summary>
public sealed class CategoryService(ICategoryRepository categories, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<CategoryView>> ListAsync(CancellationToken cancellationToken)
    {
        var list = await categories.ListWithCountsAsync(cancellationToken);
        return [.. list.Select(c => ToView(c.Category, c.DocumentCount))];
    }

    public async Task<CategoryView> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var list = await categories.ListWithCountsAsync(cancellationToken);
        var found = list.SingleOrDefault(c => c.Category.Id == id) ?? throw NotFoundException.Category(id);
        return ToView(found.Category, found.DocumentCount);
    }

    public async Task<CategoryView> CreateAsync(CategoryInput input, CancellationToken cancellationToken)
    {
        var (name, keywords) = Validate(input);
        await EnsureNameIsFreeAsync(name, exceptId: null, cancellationToken);

        var category = Category.Create(Guid.NewGuid(), name, keywords);
        categories.Add(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ToView(category, documentCount: 0);
    }

    public async Task<CategoryView> UpdateAsync(Guid id, CategoryInput input, CancellationToken cancellationToken)
    {
        var category = await categories.GetAsync(id, cancellationToken) ?? throw NotFoundException.Category(id);
        var (name, keywords) = Validate(input);
        await EnsureNameIsFreeAsync(name, id, cancellationToken);

        category.Rename(name);

        // Existing documents are not re-classified; "Process again" does that (CAT-5).
        category.ChangeKeywords(keywords);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return await GetAsync(id, cancellationToken);
    }

    /// <summary>Removes a category; its documents move to "Other" (CAT-3). "Other" cannot be removed (CAT-4).</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var category = await categories.GetAsync(id, cancellationToken) ?? throw NotFoundException.Category(id);
        try
        {
            category.EnsureCanBeRemoved();
        }
        catch (DomainException exception)
        {
            throw new ConflictException(exception.Message, exception);
        }

        await categories.RemoveAsync(category, Category.OtherId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureNameIsFreeAsync(string name, Guid? exceptId, CancellationToken cancellationToken)
    {
        if (await categories.NameExistsAsync(name, exceptId, cancellationToken))
        {
            throw RequestValidationException.For("name", $"A category named \"{name}\" already exists.");
        }
    }

    private static (string Name, IReadOnlyList<string> Keywords) Validate(CategoryInput input)
    {
        var errors = new Dictionary<string, string[]>();
        var name = input.Name?.Trim() ?? string.Empty;
        if (name.Length == 0)
        {
            errors["name"] = ["Name is required."];
        }
        else if (name.Length > Category.MaxNameLength)
        {
            errors["name"] = [$"Name must be at most {Category.MaxNameLength} characters."];
        }

        var keywords = (input.Keywords ?? []).Select(k => k?.Trim() ?? string.Empty).Where(k => k.Length > 0).ToList();
        if (keywords.Any(k => k.Length > Category.MaxKeywordLength))
        {
            errors["keywords"] = [$"Each keyword must be at most {Category.MaxKeywordLength} characters."];
        }

        if (errors.Count > 0)
        {
            throw new RequestValidationException(errors);
        }

        return (name, keywords);
    }

    private static CategoryView ToView(Category category, int documentCount) =>
        new(category.Id, category.Name, category.Keywords, category.IsBuiltIn, documentCount);
}
