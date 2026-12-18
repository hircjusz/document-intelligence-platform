using DocumentIntelligence.Application.Classification;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>What handling one <see cref="ProcessDocument"/> message did.</summary>
public enum ProcessingResult
{
    /// <summary>The text was stored and the document is Completed.</summary>
    Completed = 1,

    /// <summary>The content cannot be read; the document is Failed with <see cref="ProcessingOutcome.FailureReason"/>.</summary>
    Failed = 2,

    /// <summary>The document no longer exists or was deleted; nothing to do.</summary>
    DocumentNotFound = 3,

    /// <summary>The document is already Completed or Failed: a repeated message (PRC-5).</summary>
    AlreadyProcessed = 4,

    /// <summary>A newer attempt took the document over while this one ran; this result was discarded.</summary>
    Superseded = 5,
}

/// <param name="Result">What happened.</param>
/// <param name="PageCount">Pages stored, when Completed.</param>
/// <param name="FailureReason">The reason, when Failed.</param>
/// <param name="Category">The automatic category applied, when Completed; null when a user chose the category.</param>
public sealed record ProcessingOutcome(
    ProcessingResult Result,
    int PageCount = 0,
    FailureReason? FailureReason = null,
    ClassificationResult? Category = null)
{
    /// <summary>An outcome without pages or a failure reason.</summary>
    public static ProcessingOutcome Of(ProcessingResult result) => new(result);
}
