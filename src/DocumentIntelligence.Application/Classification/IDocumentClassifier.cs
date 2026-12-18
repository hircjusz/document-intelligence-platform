namespace DocumentIntelligence.Application.Classification;

/// <summary>
/// Picks a category for a document from its extracted text (PRC-8). Stage 1 uses
/// <see cref="KeywordDocumentClassifier"/>; an AI classifier replaces it in Stage 3 behind this port.
/// </summary>
public interface IDocumentClassifier
{
    /// <param name="pageTexts">The text of each page, in page order.</param>
    /// <param name="cancellationToken">Cancels the call.</param>
    /// <returns>The detected category; the built-in "Other" category when nothing fits.</returns>
    Task<ClassificationResult> ClassifyAsync(IReadOnlyList<string> pageTexts, CancellationToken cancellationToken);
}
