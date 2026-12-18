namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Extracted text of one page of a document. Text is stored per page so a search hit can
/// report its page (SRCH-2). The full-text index covers <see cref="Text"/>; the accent-insensitive
/// catalog folds Polish diacritics, including "ł" (SRCH-3, ADR 0003).
/// </summary>
public sealed class DocumentPage
{
    // Used by EF Core.
    private DocumentPage()
    {
        Text = string.Empty;
    }

    internal DocumentPage(Guid documentId, int pageNumber, string text)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentNullException.ThrowIfNull(text);

        DocumentId = documentId;
        PageNumber = pageNumber;
        Text = text;
    }

    /// <summary>Surrogate key; the full-text index needs a single-column unique key.</summary>
    public long Id { get; private set; }

    public Guid DocumentId { get; private set; }

    /// <summary>One-based page number.</summary>
    public int PageNumber { get; private set; }

    public string Text { get; private set; }
}
