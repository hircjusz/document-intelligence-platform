using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Application.Common;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>Metadata changes; a null property is left unchanged (PATCH semantics).</summary>
public sealed record DocumentUpdate(string? Title, Guid? CategoryId, IReadOnlyList<string>? Tags);

/// <summary>Write use cases on an existing document (DET-3, DOC-8). Reprocessing is <see cref="ReprocessDocument"/>.</summary>
public sealed class DocumentCommands(
    IDocumentRepository documents,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork,
    TimeProvider time)
{
    /// <summary>Edits title, category and tags. A category set here counts as chosen by the user (DET-3).</summary>
    public async Task UpdateAsync(Guid id, DocumentUpdate update, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(update);
        var document = await documents.GetAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);

        var errors = new Dictionary<string, string[]>();
        var title = update.Title?.Trim();
        if (title is { Length: 0 })
        {
            errors["title"] = ["Title is required."];
        }
        else if (title is { Length: > Document.MaxTitleLength })
        {
            errors["title"] = [$"Title must be at most {Document.MaxTitleLength} characters."];
        }

        if (update.Tags is { } tags && tags.Any(t => t?.Trim().Length > Document.MaxTagLength))
        {
            errors["tags"] = [$"Each tag must be at most {Document.MaxTagLength} characters."];
        }

        if (update.CategoryId is { } categoryId && !await categories.ExistsAsync(categoryId, cancellationToken))
        {
            errors["categoryId"] = ["The category does not exist."];
        }

        if (errors.Count > 0)
        {
            throw new RequestValidationException(errors);
        }

        if (title is not null)
        {
            document.Rename(title);
        }

        if (update.Tags is not null)
        {
            document.ChangeTags(update.Tags.Select(t => t ?? string.Empty));
        }

        if (update.CategoryId is { } chosen)
        {
            document.ChangeCategory(chosen);
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Soft delete (DOC-8). Deleting a deleted document again succeeds.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var document = await documents.GetIncludingDeletedAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);
        document.Delete(time.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Undo of a delete (DOC-8): the document is back with its text and search hits.</summary>
    public async Task RestoreAsync(Guid id, CancellationToken cancellationToken)
    {
        var document = await documents.GetIncludingDeletedAsync(id, cancellationToken) ?? throw NotFoundException.Document(id);
        document.Restore();
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
