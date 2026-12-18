namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// One uploaded file plus its metadata, processing status and extracted pages.
/// Status changes only through the methods below, which enforce the transitions
/// Queued → Processing → Completed or Failed (PRC-2), and back to Queued on reprocessing (PRC-7).
/// </summary>
public sealed class Document
{
    public const int MaxTitleLength = 200;
    public const int MaxFileNameLength = 255;
    public const int MaxTagLength = 50;

    private readonly List<DocumentPage> _pages = [];
    private List<string> _tags = [];

    // Used by EF Core.
    private Document()
    {
        Title = string.Empty;
        OriginalFileName = string.Empty;
        ContentType = string.Empty;
        UploadedBy = string.Empty;
    }

    private Document(
        Guid id,
        string title,
        string originalFileName,
        string contentType,
        long sizeBytes,
        DocumentLanguage language,
        IEnumerable<string> tags,
        string uploadedBy,
        DateTimeOffset uploadedAt)
    {
        Id = id;
        Title = title;
        OriginalFileName = originalFileName;
        ContentType = contentType;
        SizeBytes = sizeBytes;
        Language = language;
        _tags = NormalizeTags(tags);
        UploadedBy = uploadedBy;
        UploadedAt = uploadedAt;
        Status = DocumentStatus.Queued;
    }

    public Guid Id { get; private set; }

    public string Title { get; private set; }

    public string OriginalFileName { get; private set; }

    /// <summary>Media type detected from the file's content signature, for example application/pdf.</summary>
    public string ContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public DocumentLanguage Language { get; private set; }

    public IReadOnlyList<string> Tags => _tags;

    public DocumentStatus Status { get; private set; }

    /// <summary>Set only while the status is Failed.</summary>
    public FailureReason? FailureReason { get; private set; }

    public Guid? CategoryId { get; private set; }

    public CategorySource? CategorySource { get; private set; }

    /// <summary>Confidence of an automatic classification, between 0 and 1; null when a user chose the category.</summary>
    public double? CategoryConfidence { get; private set; }

    /// <summary>Identifier of the signed-in user who uploaded the document.</summary>
    public string UploadedBy { get; private set; }

    public DateTimeOffset UploadedAt { get; private set; }

    public DateTimeOffset? ProcessingStartedAt { get; private set; }

    /// <summary>
    /// Identifies the processing attempt that owns the document while it is Processing. A newer
    /// attempt (a redelivered message after a crash) replaces it, and the older attempt's result
    /// is then discarded (PRC-5).
    /// </summary>
    public Guid? ProcessingAttemptId { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Soft-delete flag (DOC-8): deleted documents never appear in lists or search.</summary>
    public bool IsDeleted { get; private set; }

    public DateTimeOffset? DeletedAt { get; private set; }

    public IReadOnlyList<DocumentPage> Pages => _pages;

    public int PageCount => _pages.Count;

    /// <summary>
    /// Creates a new document in the Queued status. A non-null <paramref name="categoryId"/> is a
    /// category chosen by the user; null means it is detected automatically after processing.
    /// </summary>
    public static Document Upload(
        Guid id,
        string title,
        string originalFileName,
        string contentType,
        long sizeBytes,
        DocumentLanguage language,
        IEnumerable<string> tags,
        Guid? categoryId,
        string uploadedBy,
        DateTimeOffset uploadedAt)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Document ID must not be empty.", nameof(id));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(sizeBytes);
        ArgumentNullException.ThrowIfNull(tags);
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(uploadedBy);

        var document = new Document(
            id,
            RequireText(title, MaxTitleLength, nameof(title)),
            RequireText(originalFileName, MaxFileNameLength, nameof(originalFileName)),
            contentType,
            sizeBytes,
            language,
            tags,
            uploadedBy,
            uploadedAt);

        if (categoryId is { } chosen)
        {
            document.ChangeCategory(chosen);
        }

        return document;
    }

    /// <summary>
    /// Marks the start of processing attempt <paramref name="attemptId"/>. Allowed from Queued, and
    /// from Processing so that a message redelivered after a crashed attempt can start over
    /// (at-least-once delivery, PRC-5); the new attempt then owns the document.
    /// </summary>
    public void StartProcessing(Guid attemptId, DateTimeOffset now)
    {
        if (attemptId == Guid.Empty)
        {
            throw new ArgumentException("Attempt ID must not be empty.", nameof(attemptId));
        }

        EnsureStatus(nameof(StartProcessing), DocumentStatus.Queued, DocumentStatus.Processing);

        Status = DocumentStatus.Processing;
        ProcessingStartedAt = now;
        ProcessingAttemptId = attemptId;
    }

    /// <summary>True while the document is Processing and owned by <paramref name="attemptId"/>.</summary>
    public bool IsProcessingAttempt(Guid attemptId) =>
        Status == DocumentStatus.Processing && ProcessingAttemptId == attemptId;

    /// <summary>
    /// Stores the extracted text, replacing any pages from an earlier attempt (PRC-5, PRC-7),
    /// and marks the document Completed. <paramref name="pageTexts"/> holds the text of each page, in page order.
    /// </summary>
    public void Complete(IReadOnlyList<string> pageTexts, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(pageTexts);
        EnsureStatus(nameof(Complete), DocumentStatus.Processing);

        _pages.Clear();
        for (var index = 0; index < pageTexts.Count; index++)
        {
            _pages.Add(new DocumentPage(Id, index + 1, pageTexts[index]));
        }

        Status = DocumentStatus.Completed;
        FailureReason = null;
        ProcessedAt = now;
        ProcessingAttemptId = null;
    }

    /// <summary>Marks the document Failed with an engine-neutral reason (PRC-4, PRC-6).</summary>
    public void Fail(FailureReason reason, DateTimeOffset now)
    {
        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown failure reason.");
        }

        EnsureStatus(nameof(Fail), DocumentStatus.Processing);

        _pages.Clear();
        Status = DocumentStatus.Failed;
        FailureReason = reason;
        ProcessedAt = now;
        ProcessingAttemptId = null;
    }

    /// <summary>
    /// "Process again" (PRC-7): puts a Completed or Failed document back in the queue.
    /// Existing pages stay until the next attempt completes and replaces them.
    /// </summary>
    public void Reprocess()
    {
        EnsureStatus(nameof(Reprocess), DocumentStatus.Completed, DocumentStatus.Failed);

        Status = DocumentStatus.Queued;
        FailureReason = null;
        ProcessingStartedAt = null;
        ProcessingAttemptId = null;
        ProcessedAt = null;
    }

    /// <summary>Changes the title (DET-3 edit metadata). The title is required and trimmed.</summary>
    public void Rename(string title) => Title = RequireText(title, MaxTitleLength, nameof(title));

    /// <summary>Replaces the tags; blank and duplicate (case-insensitive) tags are dropped.</summary>
    public void ChangeTags(IEnumerable<string> tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        _tags = NormalizeTags(tags);
    }

    /// <summary>Sets a category chosen by a user; automatic classification will not overwrite it.</summary>
    public void ChangeCategory(Guid categoryId)
    {
        if (categoryId == Guid.Empty)
        {
            throw new ArgumentException("Category ID must not be empty.", nameof(categoryId));
        }

        CategoryId = categoryId;
        CategorySource = Documents.CategorySource.User;
        CategoryConfidence = null;
    }

    /// <summary>
    /// Applies the result of automatic classification (PRC-8). Ignored when a user chose the category.
    /// </summary>
    /// <returns>True when the category was applied.</returns>
    public bool ApplyAutomaticCategory(Guid categoryId, double confidence)
    {
        if (categoryId == Guid.Empty)
        {
            throw new ArgumentException("Category ID must not be empty.", nameof(categoryId));
        }

        if (double.IsNaN(confidence) || confidence is < 0 or > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(confidence), confidence, "Confidence must be between 0 and 1.");
        }

        if (CategorySource == Documents.CategorySource.User)
        {
            return false;
        }

        CategoryId = categoryId;
        CategorySource = Documents.CategorySource.Automatic;
        CategoryConfidence = confidence;
        return true;
    }

    /// <summary>
    /// Moves the document to another category after its category was removed (CAT-3),
    /// keeping who set it.
    /// </summary>
    public void ReassignCategory(Guid categoryId)
    {
        if (categoryId == Guid.Empty)
        {
            throw new ArgumentException("Category ID must not be empty.", nameof(categoryId));
        }

        CategoryId = categoryId;
    }

    /// <summary>Soft-deletes the document (DOC-8). Deleting twice is a no-op.</summary>
    public void Delete(DateTimeOffset now)
    {
        if (IsDeleted)
        {
            return;
        }

        IsDeleted = true;
        DeletedAt = now;
    }

    /// <summary>Undoes a soft delete (DOC-8). Restoring a document that is not deleted is a no-op.</summary>
    public void Restore()
    {
        IsDeleted = false;
        DeletedAt = null;
    }

    private void EnsureStatus(string operation, params DocumentStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new DomainException(
                $"Cannot {operation} a document in status {Status}; allowed from {string.Join(", ", allowed)}.");
        }
    }

    private static string RequireText(string value, int maxLength, string parameterName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value, parameterName);
        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
        {
            throw new ArgumentException($"Must be at most {maxLength} characters.", parameterName);
        }

        return trimmed;
    }

    private static List<string> NormalizeTags(IEnumerable<string> tags)
    {
        var result = new List<string>();
        foreach (var tag in tags)
        {
            var trimmed = tag?.Trim();
            if (string.IsNullOrEmpty(trimmed))
            {
                continue;
            }

            if (trimmed.Length > MaxTagLength)
            {
                throw new ArgumentException($"A tag must be at most {MaxTagLength} characters.", nameof(tags));
            }

            if (!result.Contains(trimmed, StringComparer.OrdinalIgnoreCase))
            {
                result.Add(trimmed);
            }
        }

        return result;
    }
}
