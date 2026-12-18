namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>Configuration section <c>Processing</c>: rules of the OCR worker.</summary>
public sealed class ProcessingOptions
{
    public const string SectionName = "Processing";

    /// <summary>
    /// Recognized text whose average confidence (0 to 1, weighted by characters) is below this
    /// counts as unreadable (PRC-4). Text-layer pages always have confidence 1.
    /// </summary>
    public double MinimumConfidence { get; set; } = 0.6;

    /// <summary>
    /// A document with fewer letters and digits than this in all its pages counts as unreadable:
    /// OCR of a very blurry scan finds nothing, or a stray word with a misleadingly high confidence.
    /// </summary>
    public int MinimumCharacters { get; set; } = 20;

    /// <summary>
    /// Longest time one extraction may take. A document that takes longer fails with
    /// ProcessingError instead of being retried, since it would time out again.
    /// </summary>
    public TimeSpan ExtractionTimeout { get; set; } = TimeSpan.FromMinutes(20);

    /// <summary>
    /// A document Processing for longer than this is treated as stuck and failed with
    /// ProcessingError (NFR-REL-2). Keep it above <see cref="ExtractionTimeout"/> plus retries.
    /// </summary>
    public TimeSpan StuckAfter { get; set; } = TimeSpan.FromMinutes(60);

    /// <summary>How often the worker looks for stuck documents; it also looks once at start-up.</summary>
    public TimeSpan SweepInterval { get; set; } = TimeSpan.FromMinutes(10);
}
