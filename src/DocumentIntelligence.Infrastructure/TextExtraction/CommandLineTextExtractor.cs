using System.Globalization;
using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.Infrastructure.TextExtraction;

/// <summary>
/// The default <see cref="ITextExtractor"/> (ADR 0008, ADR 0013): Poppler's <c>pdftotext</c> reads
/// the text layer of each PDF page; pages without a usable text layer are rendered with
/// <c>pdftoppm</c> and recognized by Tesseract, as are PNG, JPEG and TIFF files. The tools run as
/// separate processes on a temporary copy of the file, which is deleted afterwards.
/// </summary>
internal sealed partial class CommandLineTextExtractor(
    IProcessRunner runner,
    IOptions<TextExtractionOptions> options,
    ILogger<CommandLineTextExtractor> logger) : ITextExtractor
{
    public async Task<TextExtractionResult> ExtractAsync(TextExtractionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var workDirectory = Path.Combine(
            string.IsNullOrWhiteSpace(options.Value.WorkingDirectory) ? Path.GetTempPath() : options.Value.WorkingDirectory,
            "docintel-extract",
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(workDirectory);
        try
        {
            var original = Path.Combine(workDirectory, "original");
            var file = new FileStream(original, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (file.ConfigureAwait(false))
            {
                await request.Content.CopyToAsync(file, cancellationToken);
            }

            return request.ContentType switch
            {
                "application/pdf" => await ExtractPdfAsync(original, workDirectory, request.Language, cancellationToken),
                "image/png" or "image/jpeg" or "image/tiff" => await ExtractImageAsync(original, request.Language, cancellationToken),
                _ => TextExtractionResult.Failed(FailureReason.UnsupportedFormat),
            };
        }
        finally
        {
            TryDelete(workDirectory);
        }
    }

    internal static string TesseractLanguages(DocumentLanguage language) => language switch
    {
        DocumentLanguage.Polish => "pol",
        DocumentLanguage.English => "eng",
        _ => "pol+eng",
    };

    private async Task<TextExtractionResult> ExtractImageAsync(string path, DocumentLanguage language, CancellationToken cancellationToken)
    {
        var recognized = await RecognizeAsync(path, language, cancellationToken);
        if (recognized is null)
        {
            return TextExtractionResult.Failed(FailureReason.UnsupportedFormat);
        }

        if (recognized.Count > options.Value.MaxPages)
        {
            return TextExtractionResult.Failed(FailureReason.TooLarge);
        }

        return TextExtractionResult.Success(
            [.. recognized.Select((page, index) => new ExtractedPage(index + 1, page.Text, TextSource.Recognition, page.Confidence))]);
    }

    private async Task<TextExtractionResult> ExtractPdfAsync(
        string pdf,
        string workDirectory,
        DocumentLanguage language,
        CancellationToken cancellationToken)
    {
        var info = PdfInfo.From(await runner.RunAsync(options.Value.PdfInfoPath, [pdf], cancellationToken));
        if (info.Failure is { } failure)
        {
            return TextExtractionResult.Failed(failure);
        }

        if (info.PageCount > options.Value.MaxPages)
        {
            return TextExtractionResult.Failed(FailureReason.TooLarge);
        }

        var layer = await runner.RunAsync(options.Value.PdfToTextPath, ["-enc", "UTF-8", pdf, "-"], cancellationToken);
        if (layer.ExitCode != 0)
        {
            throw new InvalidOperationException($"pdftotext failed with exit code {layer.ExitCode}: {Truncate(layer.StandardError)}");
        }

        var pages = new ExtractedPage[info.PageCount];
        var layerTexts = SplitPages(layer.StandardOutput, info.PageCount);
        var scanned = new List<int>();
        for (var index = 0; index < info.PageCount; index++)
        {
            var text = layerTexts[index];
            if (TextQuality.CountLettersAndDigits(text) >= options.Value.MinTextLayerCharacters)
            {
                pages[index] = new ExtractedPage(index + 1, text, TextSource.TextLayer, 1);
            }
            else
            {
                scanned.Add(index + 1);
            }
        }

        foreach (var batch in scanned.Chunk(Math.Max(1, options.Value.OcrBatchPages)))
        {
            var images = new List<string>(batch.Length);
            foreach (var pageNumber in batch)
            {
                images.Add(await RenderPageAsync(pdf, pageNumber, workDirectory, cancellationToken));
            }

            var list = Path.Combine(workDirectory, "pages.txt");
            await File.WriteAllLinesAsync(list, images, cancellationToken);
            var recognized = await RecognizeAsync(list, language, cancellationToken)
                ?? throw new InvalidOperationException("Tesseract could not read the rendered PDF pages.");
            if (recognized.Count != batch.Length)
            {
                throw new InvalidOperationException($"Tesseract returned {recognized.Count} pages for {batch.Length} rendered pages.");
            }

            for (var i = 0; i < batch.Length; i++)
            {
                pages[batch[i] - 1] = new ExtractedPage(batch[i], recognized[i].Text, TextSource.Recognition, recognized[i].Confidence);
            }

            foreach (var image in images)
            {
                File.Delete(image);
            }
        }

        LogPdfExtracted(info.PageCount, info.PageCount - scanned.Count, scanned.Count);
        return TextExtractionResult.Success(pages);
    }

    private async Task<string> RenderPageAsync(string pdf, int pageNumber, string workDirectory, CancellationToken cancellationToken)
    {
        var page = pageNumber.ToString(CultureInfo.InvariantCulture);
        var prefix = Path.Combine(workDirectory, $"page-{page}");
        var result = await runner.RunAsync(
            options.Value.PdfToPpmPath,
            ["-r", options.Value.RenderDpi.ToString(CultureInfo.InvariantCulture), "-gray", "-png", "-f", page, "-l", page, "-singlefile", pdf, prefix],
            cancellationToken);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"pdftoppm failed on page {page} with exit code {result.ExitCode}: {Truncate(result.StandardError)}");
        }

        return prefix + ".png";
    }

    /// <summary>
    /// Runs Tesseract on an image (all frames of a TIFF) or on a list file of images.
    /// Returns null when Tesseract cannot read the image at all.
    /// </summary>
    private async Task<IReadOnlyList<RecognizedPage>?> RecognizeAsync(string input, DocumentLanguage language, CancellationToken cancellationToken)
    {
        var result = await runner.RunAsync(
            options.Value.TesseractPath,
            [input, "stdout", "-l", TesseractLanguages(language), "tsv"],
            cancellationToken);

        if (result.ExitCode != 0)
        {
            if (result.StandardError.Contains("cannot be read", StringComparison.OrdinalIgnoreCase)
                || result.StandardError.Contains("Error in pixRead", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            throw new InvalidOperationException($"Tesseract failed with exit code {result.ExitCode}: {Truncate(result.StandardError)}");
        }

        return TesseractTsv.Parse(result.StandardOutput);
    }

    /// <summary>pdftotext ends every page with a form feed; returns exactly <paramref name="pageCount"/> texts.</summary>
    internal static string[] SplitPages(string text, int pageCount)
    {
        var parts = text.Split('\f');
        var pages = new string[pageCount];
        for (var i = 0; i < pageCount; i++)
        {
            pages[i] = i < parts.Length ? parts[i].Trim() : string.Empty;
        }

        return pages;
    }

    private static string Truncate(string text) => text.Length <= 500 ? text.Trim() : text[..500];

    private void TryDelete(string directory)
    {
        try
        {
            Directory.Delete(directory, recursive: true);
        }
        catch (IOException e)
        {
            LogCleanupFailed(e, directory);
        }
        catch (UnauthorizedAccessException e)
        {
            LogCleanupFailed(e, directory);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Extracted a {PageCount}-page PDF: {TextLayerPages} pages from the text layer, {RecognizedPages} by OCR")]
    private partial void LogPdfExtracted(int pageCount, int textLayerPages, int recognizedPages);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not delete the temporary folder {Directory}")]
    private partial void LogCleanupFailed(Exception exception, string directory);
}
