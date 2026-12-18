using DocumentIntelligence.Application.Categories;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>
/// Uploads one file (UPL-5, UPL-7): validates the form fields, checks the content signature,
/// streams the file to storage, then saves the Queued document and its processing request in one
/// transaction (outbox, NFR-REL-3). If anything fails after the file was stored, the file is
/// deleted again so no orphan stays behind.
/// </summary>
public sealed class UploadDocumentHandler(
    IDocumentFileStore files,
    IDocumentRepository documents,
    ICategoryRepository categories,
    IUploadIdempotency idempotency,
    IProcessingRequests processingRequests,
    IUnitOfWork unitOfWork,
    UploadPolicy policy,
    TimeProvider time)
{
    /// <summary>File name stored when the client sent none.</summary>
    public const string DefaultFileName = "upload";

    public async Task<UploadDocumentResult> HandleAsync(
        UploadDocumentCommand command,
        Stream content,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(content);

        var (fields, errors) = await ValidateAsync(command, cancellationToken).ConfigureAwait(false);
        if (errors.Count > 0)
        {
            return new UploadDocumentResult.Invalid(errors);
        }

        if (fields.IdempotencyKey is { } key
            && await idempotency.FindDocumentAsync(command.UploadedBy, key, cancellationToken).ConfigureAwait(false) is { } earlierId)
        {
            return await ReplayAsync(earlierId, cancellationToken).ConfigureAwait(false);
        }

        var header = new byte[FileSignature.HeaderLength];
        var headerLength = await content.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        var contentType = FileSignature.Detect(header.AsSpan(0, headerLength));
        if (contentType is null)
        {
            return new UploadDocumentResult.UnsupportedType();
        }

        var documentId = Guid.CreateVersion7();
        var upload = new UploadContentStream(header, headerLength, content, policy.MaxFileSizeBytes);
        try
        {
            await files.SaveAsync(documentId, upload, contentType, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception e) when (e is FileTooLargeException || upload.LimitExceeded)
        {
            // Checked by count too: a storage SDK may wrap the stream's exception in its own.
            await DeleteFileQuietlyAsync(documentId).ConfigureAwait(false);
            return new UploadDocumentResult.TooLarge(policy.MaxFileSizeBytes);
        }
        catch
        {
            await DeleteFileQuietlyAsync(documentId).ConfigureAwait(false);
            throw;
        }

        try
        {
            var document = Document.Upload(
                documentId,
                fields.Title,
                fields.FileName,
                contentType,
                upload.BytesRead,
                fields.Language,
                fields.Tags,
                fields.CategoryId,
                command.UploadedBy,
                time.GetUtcNow());

            documents.Add(document);
            processingRequests.Request(documentId);
            if (fields.IdempotencyKey is { } newKey)
            {
                idempotency.Remember(command.UploadedBy, newKey, documentId);
            }

            await unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new UploadDocumentResult.Accepted(documentId, document.Status, Replayed: false);
        }
        catch (DuplicateIdempotencyKeyException)
        {
            // A concurrent request with the same key committed first: return its document.
            await DeleteFileQuietlyAsync(documentId).ConfigureAwait(false);
            var winnerId = await idempotency.FindDocumentAsync(command.UploadedBy, fields.IdempotencyKey!, cancellationToken)
                .ConfigureAwait(false);
            return winnerId is { } id
                ? await ReplayAsync(id, cancellationToken).ConfigureAwait(false)
                : throw new InvalidOperationException("The competing upload with the same Idempotency-Key was not found.");
        }
        catch
        {
            await DeleteFileQuietlyAsync(documentId).ConfigureAwait(false);
            throw;
        }
    }

    private async Task<UploadDocumentResult> ReplayAsync(Guid documentId, CancellationToken cancellationToken)
    {
        var earlier = await documents.GetAsync(documentId, cancellationToken).ConfigureAwait(false);

        // A soft-deleted document still answers with its ID; its status is the last one it had.
        return new UploadDocumentResult.Accepted(documentId, earlier?.Status ?? DocumentStatus.Queued, Replayed: true);
    }

    private async Task<(ValidFields Fields, Dictionary<string, string[]> Errors)> ValidateAsync(
        UploadDocumentCommand command,
        CancellationToken cancellationToken)
    {
        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);

        var title = command.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors["title"] = ["A title is required."];
        }
        else if (title.Length > Document.MaxTitleLength)
        {
            errors["title"] = [$"The title must be at most {Document.MaxTitleLength} characters."];
        }

        var tags = command.Tags.Select(t => t?.Trim()).OfType<string>().Where(t => t.Length > 0).ToList();
        if (tags.Count > UploadPolicy.MaxTags)
        {
            errors["tags"] = [$"At most {UploadPolicy.MaxTags} tags are allowed."];
        }
        else if (tags.Any(t => t.Length > Document.MaxTagLength))
        {
            errors["tags"] = [$"A tag must be at most {Document.MaxTagLength} characters."];
        }

        DocumentLanguage language = DocumentLanguage.Auto;
        if (!TryParseLanguage(command.Language, out language))
        {
            errors["language"] = ["The language must be auto, pl or en."];
        }

        Guid? categoryId = null;
        if (!string.IsNullOrWhiteSpace(command.CategoryId))
        {
            if (!Guid.TryParse(command.CategoryId, out var parsed) || parsed == Guid.Empty)
            {
                errors["categoryId"] = ["The category ID is not valid."];
            }
            else if (!await categories.ExistsAsync(parsed, cancellationToken).ConfigureAwait(false))
            {
                errors["categoryId"] = ["The category does not exist."];
            }
            else
            {
                categoryId = parsed;
            }
        }

        var key = command.IdempotencyKey?.Trim();
        if (key is { Length: 0 })
        {
            key = null;
        }

        if (key is not null && (key.Length > UploadPolicy.MaxIdempotencyKeyLength || key.Any(c => c is < '!' or > '~')))
        {
            errors["Idempotency-Key"] =
                [$"The Idempotency-Key must be 1 to {UploadPolicy.MaxIdempotencyKeyLength} printable ASCII characters without spaces."];
        }

        var fields = new ValidFields(title, NormalizeFileName(command.FileName), categoryId, tags, language, key);
        return (fields, errors);
    }

    private static bool TryParseLanguage(string? value, out DocumentLanguage language)
    {
        switch (value?.Trim().ToUpperInvariant())
        {
            case null or "" or "AUTO":
                language = DocumentLanguage.Auto;
                return true;
            case "PL":
                language = DocumentLanguage.Polish;
                return true;
            case "EN":
                language = DocumentLanguage.English;
                return true;
            default:
                language = DocumentLanguage.Auto;
                return false;
        }
    }

    /// <summary>
    /// Keeps only the last path segment (browsers on Windows may send a full path), drops control
    /// characters and shortens it to the stored length, keeping the extension.
    /// </summary>
    private static string NormalizeFileName(string? fileName)
    {
        var name = fileName ?? string.Empty;
        var lastSeparator = name.LastIndexOfAny(['/', '\\']);
        name = new string(name[(lastSeparator + 1)..].Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (name.Length == 0)
        {
            return DefaultFileName;
        }

        if (name.Length <= Document.MaxFileNameLength)
        {
            return name;
        }

        var extension = Path.GetExtension(name);
        if (extension.Length is 0 or > 16)
        {
            return name[..Document.MaxFileNameLength];
        }

        return name[..(Document.MaxFileNameLength - extension.Length)] + extension;
    }

    private async Task DeleteFileQuietlyAsync(Guid documentId)
    {
        try
        {
            // Not tied to the request's token: clean up even when the client went away.
            await files.DeleteAsync(documentId, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Best effort: the original error matters more than a failed cleanup.
        catch (Exception)
#pragma warning restore CA1031
        {
        }
    }

    private sealed record ValidFields(
        string Title,
        string FileName,
        Guid? CategoryId,
        IReadOnlyList<string> Tags,
        DocumentLanguage Language,
        string? IdempotencyKey);
}
