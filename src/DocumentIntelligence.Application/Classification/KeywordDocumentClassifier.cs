using DocumentIntelligence.Application.Categories;

namespace DocumentIntelligence.Application.Classification;

/// <summary>
/// Stage 1 classifier (PRC-8): scores the current categories' keywords against the text with
/// <see cref="KeywordScorer"/>. Categories are read on every call, so keyword changes apply to the
/// next processed document (CAT-5).
/// </summary>
public sealed class KeywordDocumentClassifier(ICategoryRepository categories) : IDocumentClassifier
{
    public async Task<ClassificationResult> ClassifyAsync(IReadOnlyList<string> pageTexts, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(pageTexts);

        var all = await categories.ListAsync(cancellationToken);
        return KeywordScorer.Classify(
            pageTexts,
            all.Where(c => c.Keywords.Count > 0).Select(c => new CategoryKeywords(c.Id, c.Keywords)));
    }
}
