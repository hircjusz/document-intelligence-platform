using System.Globalization;
using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Infrastructure.TextExtraction;

/// <summary>What <c>pdfinfo</c> says about a PDF: its page count, or why it cannot be opened.</summary>
internal sealed record PdfInfo(int PageCount, FailureReason? Failure)
{
    /// <summary>Reads pdfinfo's result: exit code 0 and a "Pages:" line, or an error message.</summary>
    public static PdfInfo From(ProcessResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        if (result.ExitCode != 0)
        {
            // Poppler reports "Incorrect password" for a PDF that needs a password to open.
            return result.StandardError.Contains("password", StringComparison.OrdinalIgnoreCase)
                ? new PdfInfo(0, FailureReason.Encrypted)
                : new PdfInfo(0, FailureReason.UnsupportedFormat);
        }

        foreach (var line in result.StandardOutput.Split('\n'))
        {
            if (line.StartsWith("Pages:", StringComparison.Ordinal)
                && int.TryParse(line.AsSpan("Pages:".Length).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var pages))
            {
                return new PdfInfo(pages, null);
            }
        }

        return new PdfInfo(0, FailureReason.UnsupportedFormat);
    }
}
