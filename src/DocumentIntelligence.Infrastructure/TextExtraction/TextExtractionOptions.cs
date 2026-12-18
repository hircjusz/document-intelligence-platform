namespace DocumentIntelligence.Infrastructure.TextExtraction;

/// <summary>
/// Configuration section <c>TextExtraction</c>: the command-line tools of the default extractor
/// (Poppler for PDFs, Tesseract for OCR; ADR 0013). The worker image installs them on the PATH.
/// </summary>
public sealed class TextExtractionOptions
{
    public const string SectionName = "TextExtraction";

    public string TesseractPath { get; set; } = "tesseract";

    public string PdfInfoPath { get; set; } = "pdfinfo";

    public string PdfToTextPath { get; set; } = "pdftotext";

    public string PdfToPpmPath { get; set; } = "pdftoppm";

    /// <summary>Resolution for rendering PDF pages without a usable text layer before OCR.</summary>
    public int RenderDpi { get; set; } = 300;

    /// <summary>
    /// A PDF page whose text layer has fewer letters and digits than this is treated as a scan
    /// and goes through OCR (a scanner often adds a short header or page number as text).
    /// </summary>
    public int MinTextLayerCharacters { get; set; } = 30;

    /// <summary>Documents with more pages fail with TooLarge.</summary>
    public int MaxPages { get; set; } = 500;

    /// <summary>Pages rendered and recognized per OCR run, which bounds the temporary disk space.</summary>
    public int OcrBatchPages { get; set; } = 20;

    /// <summary>Folder for temporary files; the system temp folder when empty.</summary>
    public string? WorkingDirectory { get; set; }
}
