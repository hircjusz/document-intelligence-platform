using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Upload;

/// <summary>Outcome of an upload; the API maps each case to a status code.</summary>
public abstract record UploadDocumentResult
{
    private UploadDocumentResult()
    {
    }

    /// <summary>
    /// The file is stored and processing is requested. <paramref name="Replayed"/> is true when an
    /// earlier upload with the same Idempotency-Key is returned instead of a new document.
    /// </summary>
    public sealed record Accepted(Guid DocumentId, DocumentStatus Status, bool Replayed) : UploadDocumentResult;

    /// <summary>One or more form fields are invalid; keys are field names.</summary>
    public sealed record Invalid(IReadOnlyDictionary<string, string[]> Errors) : UploadDocumentResult;

    /// <summary>The content is not a PDF, PNG, JPEG or TIFF file.</summary>
    public sealed record UnsupportedType : UploadDocumentResult;

    /// <summary>The file is larger than <paramref name="MaxFileSizeBytes"/>.</summary>
    public sealed record TooLarge(long MaxFileSizeBytes) : UploadDocumentResult;
}
