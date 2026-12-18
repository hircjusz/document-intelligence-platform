using DocumentIntelligence.Domain.Documents;

namespace DocumentIntelligence.Application.Documents.Processing;

/// <summary>Decides whether extracted text is good enough to keep (PRC-4).</summary>
public static class TextQuality
{
    /// <summary>
    /// Returns <see cref="FailureReason.Unreadable"/> when the document has too few letters and
    /// digits, or when its recognized (OCR) text has a low average confidence; otherwise null.
    /// </summary>
    public static FailureReason? Assess(IReadOnlyList<ExtractedPage> pages, ProcessingOptions options)
    {
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(options);

        var characters = 0;
        var recognizedCharacters = 0;
        var weightedConfidence = 0d;
        foreach (var page in pages)
        {
            var count = CountLettersAndDigits(page.Text);
            characters += count;
            if (page.Source == TextSource.Recognition)
            {
                recognizedCharacters += count;
                weightedConfidence += page.Confidence * count;
            }
        }

        if (characters < options.MinimumCharacters)
        {
            return FailureReason.Unreadable;
        }

        if (recognizedCharacters > 0 && weightedConfidence / recognizedCharacters < options.MinimumConfidence)
        {
            return FailureReason.Unreadable;
        }

        return null;
    }

    public static int CountLettersAndDigits(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var count = 0;
        foreach (var c in text)
        {
            if (char.IsLetterOrDigit(c))
            {
                count++;
            }
        }

        return count;
    }
}
