using DocumentIntelligence.Application.Documents.Processing;
using DocumentIntelligence.Domain.Documents;
using DocumentIntelligence.Infrastructure.TextExtraction;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace DocumentIntelligence.UnitTests.Infrastructure.TextExtraction;

/// <summary>The extractor's decisions, with the command-line tools replaced by canned results.</summary>
public sealed class CommandLineTextExtractorTests : IDisposable
{
    private const string TsvHeader = "level\tpage_num\tblock_num\tpar_num\tline_num\tword_num\tleft\ttop\twidth\theight\tconf\ttext";
    private static readonly string _textLayerPage = "Faktura VAT nr 2026/12/001. Termin płatności: 14 dni.";

    private readonly FakeRunner _runner = new();
    private readonly string _workDirectory = Path.Combine(Path.GetTempPath(), $"extractor-tests-{Guid.NewGuid():N}");

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Pdf_pages_with_a_text_layer_skip_ocr_and_scanned_pages_are_rendered_and_recognized()
    {
        _runner.On("pdfinfo", Ok("Title: x\nPages:          3\nEncrypted:      no\n"));
        _runner.On("pdftotext", Ok($"{_textLayerPage}\f12\f{_textLayerPage}\f"));
        _runner.On("pdftoppm", Ok(string.Empty));
        _runner.On("tesseract", Ok(Tsv(("Skan strony drugiej", 92))));

        var result = await ExtractAsync("application/pdf", DocumentLanguage.Polish);

        Assert.True(result.Succeeded);
        Assert.Equal([TextSource.TextLayer, TextSource.Recognition, TextSource.TextLayer], result.Pages.Select(p => p.Source));
        Assert.Equal("Skan strony drugiej", result.Pages[1].Text);
        Assert.Equal(0.92, result.Pages[1].Confidence, 6);
        Assert.Equal([1, 2, 3], result.Pages.Select(p => p.PageNumber));

        var render = Assert.Single(_runner.Calls, c => c.FileName == "pdftoppm");
        Assert.Equal(["-r", "300", "-gray", "-png", "-f", "2", "-l", "2", "-singlefile"], render.Arguments.Take(9));
        var ocr = Assert.Single(_runner.Calls, c => c.FileName == "tesseract");
        Assert.Equal(["stdout", "-l", "pol", "tsv"], ocr.Arguments.Skip(1));
    }

    [Fact]
    public async Task A_pdf_that_needs_a_password_is_encrypted()
    {
        _runner.On("pdfinfo", new ProcessResult(1, string.Empty, "Command Line Error: Incorrect password\n"));

        var result = await ExtractAsync("application/pdf");

        Assert.Equal(FailureReason.Encrypted, result.Failure);
    }

    [Fact]
    public async Task A_broken_pdf_is_unsupported()
    {
        _runner.On("pdfinfo", new ProcessResult(1, string.Empty, "Syntax Error: Couldn't find trailer dictionary\n"));

        var result = await ExtractAsync("application/pdf");

        Assert.Equal(FailureReason.UnsupportedFormat, result.Failure);
    }

    [Fact]
    public async Task A_pdf_over_the_page_limit_is_too_large()
    {
        _runner.On("pdfinfo", Ok("Pages:          501\n"));

        var result = await ExtractAsync("application/pdf");

        Assert.Equal(FailureReason.TooLarge, result.Failure);
        Assert.DoesNotContain(_runner.Calls, c => c.FileName == "pdftotext");
    }

    [Fact]
    public async Task Images_are_recognized_page_by_page_with_both_languages_by_default()
    {
        _runner.On("tesseract", Ok(Tsv(("Strona pierwsza", 90)) + Tsv(("Strona druga", 80)).Replace(TsvHeader + "\n", string.Empty, StringComparison.Ordinal)));

        var result = await ExtractAsync("image/tiff");

        Assert.Equal(["Strona pierwsza", "Strona druga"], result.Pages.Select(p => p.Text));
        Assert.All(result.Pages, p => Assert.Equal(TextSource.Recognition, p.Source));
        Assert.Contains("pol+eng", Assert.Single(_runner.Calls).Arguments);
    }

    [Fact]
    public async Task An_image_tesseract_cannot_read_is_unsupported()
    {
        _runner.On("tesseract", new ProcessResult(1, string.Empty, "Error in pixReadStream: Unknown format: no pix returned\nImage file /tmp/x cannot be read!\n"));

        var result = await ExtractAsync("image/png");

        Assert.Equal(FailureReason.UnsupportedFormat, result.Failure);
    }

    [Fact]
    public async Task Any_other_tool_failure_is_thrown_for_a_retry()
    {
        _runner.On("tesseract", new ProcessResult(134, string.Empty, "Segmentation fault"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => ExtractAsync("image/png"));
    }

    [Fact]
    public async Task Other_types_are_unsupported()
    {
        var result = await ExtractAsync("application/zip");

        Assert.Equal(FailureReason.UnsupportedFormat, result.Failure);
        Assert.Empty(_runner.Calls);
    }

    [Fact]
    public async Task The_temporary_copy_is_deleted_afterwards()
    {
        _runner.On("tesseract", Ok(Tsv(("Strona", 90))));

        await ExtractAsync("image/png");

        Assert.Empty(Directory.EnumerateFileSystemEntries(Path.Combine(_workDirectory, "docintel-extract")));
    }

    [Fact]
    public void Missing_trailing_pages_of_pdftotext_output_are_empty() =>
        Assert.Equal(["a", "b", string.Empty], CommandLineTextExtractor.SplitPages("a\fb", 3));

    public void Dispose()
    {
        if (Directory.Exists(_workDirectory))
        {
            Directory.Delete(_workDirectory, recursive: true);
        }
    }

    private Task<TextExtractionResult> ExtractAsync(string contentType, DocumentLanguage language = DocumentLanguage.Auto)
    {
        var extractor = new CommandLineTextExtractor(
            _runner,
            Options.Create(new TextExtractionOptions { WorkingDirectory = _workDirectory }),
            NullLogger<CommandLineTextExtractor>.Instance);
        return extractor.ExtractAsync(new TextExtractionRequest(new MemoryStream([1, 2, 3]), contentType, language), Cancellation);
    }

    private static ProcessResult Ok(string output) => new(0, output, string.Empty);

    private static string Tsv(params (string Text, int Confidence)[] lines)
    {
        var rows = new List<string> { TsvHeader, "1\t1\t0\t0\t0\t0\t0\t0\t2480\t3508\t-1\t" };
        for (var line = 0; line < lines.Length; line++)
        {
            var words = lines[line].Text.Split(' ');
            for (var word = 0; word < words.Length; word++)
            {
                rows.Add($"5\t1\t1\t1\t{line + 1}\t{word + 1}\t0\t0\t1\t1\t{lines[line].Confidence}\t{words[word]}");
            }
        }

        return string.Join('\n', rows) + "\n";
    }

    private sealed class FakeRunner : IProcessRunner
    {
        private readonly Dictionary<string, ProcessResult> _results = [];

        public List<(string FileName, IReadOnlyList<string> Arguments)> Calls { get; } = [];

        public void On(string fileName, ProcessResult result) => _results[fileName] = result;

        public Task<ProcessResult> RunAsync(string fileName, IReadOnlyList<string> arguments, CancellationToken cancellationToken)
        {
            Calls.Add((fileName, arguments));
            return Task.FromResult(_results.TryGetValue(fileName, out var result)
                ? result
                : throw new InvalidOperationException($"Unexpected call to {fileName}."));
        }
    }
}
