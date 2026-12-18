using DocumentIntelligence.Domain.Categories;

namespace DocumentIntelligence.Application.Classification;

/// <summary>The category detected for a document.</summary>
/// <param name="CategoryId">The detected category.</param>
/// <param name="Confidence">Between 0 and 1; 0 when no category fitted and the document went to "Other".</param>
public sealed record ClassificationResult(Guid CategoryId, double Confidence)
{
    /// <summary>No category fitted, or several fitted equally well: the built-in "Other" category.</summary>
    public static ClassificationResult Other { get; } = new(Category.OtherId, 0);
}
