using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents;

/// <summary>A plain-language explanation of a failure reason and what to do about it (DET-4).</summary>
public sealed record FailureDescription(string Message, string Advice);

/// <summary>Engine-neutral messages and advice for each failure reason (PRC-4).</summary>
public static class FailureDescriptions
{
    public static FailureDescription Describe(FailureReason reason) => reason switch
    {
        FailureReason.Unreadable => new(
            "The scan is too blurry to read.",
            "Upload a sharper scan (at least 300 DPI) or a PDF with a text layer."),
        FailureReason.UnsupportedFormat => new(
            "The file is not a supported PDF or image.",
            "Upload a PDF, PNG, JPG or TIFF file."),
        FailureReason.Encrypted => new(
            "The file is password-protected.",
            "Remove the password and upload the file again."),
        FailureReason.TooLarge => new(
            "The file is too large to process.",
            "Upload a smaller file or split it into parts."),
        FailureReason.ProcessingError => new(
            "Processing failed after several attempts.",
            "Try again later. If it keeps failing, upload the file again."),
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unknown failure reason."),
    };
}
