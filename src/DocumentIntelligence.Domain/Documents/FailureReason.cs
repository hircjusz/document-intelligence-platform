namespace DocumentIntelligence.Domain.Documents;

/// <summary>
/// Engine-neutral reason why processing failed (PRC-4, PRC-6). Clients map each code to a
/// plain-language message and advice; no OCR engine detail is ever stored here.
/// </summary>
public enum FailureReason
{
    /// <summary>The content could not be read reliably, for example a blurry scan.</summary>
    Unreadable = 1,

    /// <summary>The file is not a supported PDF or image.</summary>
    UnsupportedFormat = 2,

    /// <summary>The file is password-protected or encrypted.</summary>
    Encrypted = 3,

    /// <summary>The file exceeds a size or page limit.</summary>
    TooLarge = 4,

    /// <summary>Processing failed after all retries.</summary>
    ProcessingError = 5,
}
