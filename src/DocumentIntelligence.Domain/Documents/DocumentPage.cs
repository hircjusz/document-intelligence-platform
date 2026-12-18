namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Extracted text of one page of a document. Text is stored per page so a search hit can
/// report its page (SRCH-2). <see cref="FoldedText"/> is the diacritic-folded copy that the
/// full-text index searches (SRCH-3, ADR 0003).
/// </summary>
public sealed class DocumentPage
{
    // Used by EF Core.
    private DocumentPage()
    {
        Text = string.Empty;
        FoldedText = string.Empty;
    }

    internal DocumentPage(Guid documentId, int pageNumber, string text)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentNullException.ThrowIfNull(text);

        DocumentId = documentId;
        PageNumber = pageNumber;
        Text = text;
        FoldedText = SearchTextFolding.Fold(text);
    }

    /// <summary>Surrogate key; the full-text index needs a single-column unique key.</summary>
    public long Id { get; private set; }

    public Guid DocumentId { get; private set; }

    /// <summary>One-based page number.</summary>
    public int PageNumber { get; private set; }

    public string Text { get; private set; }

    public string FoldedText { get; private set; }
}
