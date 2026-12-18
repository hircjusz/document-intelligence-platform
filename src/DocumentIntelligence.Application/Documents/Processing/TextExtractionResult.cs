using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>Where the text of a page came from.</summary>
public enum TextSource
{
    /// <summary>Read from the PDF's text layer, without OCR.</summary>
    TextLayer = 1,

    /// <summary>Recognized from an image of the page (OCR).</summary>
    Recognition = 2,
}

/// <summary>Text of one page.</summary>
/// <param name="PageNumber">One-based page number.</param>
/// <param name="Text">The page text; empty for a blank page.</param>
/// <param name="Source">How the text was obtained.</param>
/// <param name="Confidence">Between 0 and 1; 1 for a text layer. Weighted by characters for recognized text.</param>
public sealed record ExtractedPage(int PageNumber, string Text, TextSource Source, double Confidence);

/// <summary>The pages of a document, or the engine-neutral reason why its content cannot be read.</summary>
public sealed class TextExtractionResult
{
    private TextExtractionResult(IReadOnlyList<ExtractedPage> pages, FailureReason? failure)
    {
        Pages = pages;
        Failure = failure;
    }

    /// <summary>The pages in page order; empty when <see cref="Failure"/> is set.</summary>
    public IReadOnlyList<ExtractedPage> Pages { get; }

    public FailureReason? Failure { get; }

    public bool Succeeded => Failure is null;

    public static TextExtractionResult Success(IReadOnlyList<ExtractedPage> pages)
    {
        ArgumentNullException.ThrowIfNull(pages);
        return new TextExtractionResult(pages, null);
    }

    public static TextExtractionResult Failed(FailureReason reason) => new([], reason);
}
