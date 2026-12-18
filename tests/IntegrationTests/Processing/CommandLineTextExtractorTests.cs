using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.TextExtraction;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.IntegrationTests.Processing;

/// <summary>The default extractor against the real Poppler and Tesseract tools.</summary>
public sealed class CommandLineTextExtractorTests
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_text_pdf_is_read_from_its_text_layer_with_polish_letters()
    {
        OcrTools.SkipIfUnavailable();
        var pdf = OcrFixtures.TextPdf(OcrFixtures.InvoiceLines, ["Strona druga: warunki dostawy i odbioru towaru"]);

        var result = await ExtractAsync(pdf, "application/pdf", DocumentLanguage.Polish);

        Assert.True(result.Succeeded);
        Assert.Equal(2, result.Pages.Count);
        Assert.All(result.Pages, p => Assert.Equal(TextSource.TextLayer, p.Source));
        Assert.Contains("Termin płatności: 14 dni", result.Pages[0].Text, StringComparison.Ordinal);
        Assert.Contains("Zażółć gęślą jaźń", result.Pages[0].Text, StringComparison.Ordinal);
        Assert.Contains("warunki dostawy", result.Pages[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_scanned_pdf_goes_through_ocr()
    {
        OcrTools.SkipIfUnavailable();

        var result = await ExtractAsync(OcrFixtures.ScannedPdf(OcrFixtures.InvoiceLines), "application/pdf", DocumentLanguage.Auto);

        var page = Assert.Single(result.Pages);
        Assert.Equal(TextSource.Recognition, page.Source);
        Assert.Contains("płatności", page.Text, StringComparison.Ordinal);
        Assert.Contains("2026/12/001", page.Text, StringComparison.Ordinal);
        Assert.True(page.Confidence > 0.8, $"Confidence {page.Confidence}");
    }

    [Fact]
    public async Task A_png_scan_is_recognized_with_polish_letters()
    {
        OcrTools.SkipIfUnavailable();

        var result = await ExtractAsync(OcrFixtures.Png(OcrFixtures.InvoiceLines), "image/png", DocumentLanguage.Polish);

        var page = Assert.Single(result.Pages);
        Assert.Contains("Spółka", page.Text, StringComparison.Ordinal);
        Assert.Contains("gęślą", page.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_blurred_scan_yields_no_usable_text()
    {
        OcrTools.SkipIfUnavailable();

        var result = await ExtractAsync(OcrFixtures.BlurredPng(OcrFixtures.InvoiceLines), "image/png", DocumentLanguage.Auto);

        Assert.True(result.Succeeded);
        Assert.Equal(FailureReason.Unreadable, TextQuality.Assess(result.Pages, new ProcessingOptions()));
    }

    [Fact]
    public async Task A_pdf_with_a_text_page_and_a_scanned_page_mixes_both_sources()
    {
        OcrTools.SkipIfUnavailable();
        var scan = OcrFixtures.ScannedPdf(OcrFixtures.InvoiceLines);
        var mixed = MergeFirstPages(OcrFixtures.TextPdf(["Umowa najmu lokalu nr 7/2026", "zawarta w Gdańsku"]), scan);

        var result = await ExtractAsync(mixed, "application/pdf", DocumentLanguage.Auto);

        Assert.Equal([TextSource.TextLayer, TextSource.Recognition], result.Pages.Select(p => p.Source));
        Assert.Contains("Gdańsku", result.Pages[0].Text, StringComparison.Ordinal);
        Assert.Contains("płatności", result.Pages[1].Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_file_that_is_not_really_a_pdf_is_unsupported()
    {
        OcrTools.SkipIfUnavailable();

        var result = await ExtractAsync("%PDF-1.7\nnot a pdf at all"u8.ToArray(), "application/pdf", DocumentLanguage.Auto);

        Assert.Equal(FailureReason.UnsupportedFormat, result.Failure);
    }

    private static byte[] MergeFirstPages(params byte[][] pdfs)
    {
        var builder = new UglyToad.PdfPig.Writer.PdfDocumentBuilder();
        foreach (var pdf in pdfs)
        {
            using var document = UglyToad.PdfPig.PdfDocument.Open(pdf);
            builder.AddPage(document, 1);
        }

        return builder.Build();
    }

    private static Task<TextExtractionResult> ExtractAsync(byte[] content, string contentType, DocumentLanguage language)
    {
        var extractor = new CommandLineTextExtractor(
            new ProcessRunner(),
            Options.Create(new TextExtractionOptions()),
            NullLogger<CommandLineTextExtractor>.Instance);
        return extractor.ExtractAsync(new TextExtractionRequest(new MemoryStream(content), contentType, language), Cancellation);
    }
}
