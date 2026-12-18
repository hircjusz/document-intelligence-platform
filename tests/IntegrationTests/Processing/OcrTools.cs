namespace DocumentIntelligence.IntegrationTests.Processing;

/// <summary>
/// The command-line tools of the text extractor (Tesseract with pol and eng, Poppler) and a
/// TrueType font with Polish letters for the fixtures. Tests that need them are skipped when they
/// are missing, unless DOCINTEL_REQUIRE_OCR=true (the local-stack workflow), which fails instead.
/// Install on Ubuntu: apt-get install tesseract-ocr tesseract-ocr-pol tesseract-ocr-eng poppler-utils fonts-dejavu-core.
/// </summary>
internal static class OcrTools
{
    public const string RequireVariable = "DOCINTEL_REQUIRE_OCR";

    private static readonly string[] _tools = ["tesseract", "pdfinfo", "pdftotext", "pdftoppm"];

    private static readonly string[] _fontCandidates =
    [
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/dejavu/DejaVuSans.ttf",
        "/usr/share/fonts/TTF/DejaVuSans.ttf",
        "C:\\Windows\\Fonts\\arial.ttf",
    ];

    public static string? FontPath => _fontCandidates.FirstOrDefault(File.Exists);

    public static void SkipIfUnavailable()
    {
        var missing = _tools.Where(tool => FindOnPath(tool) is null).ToList();
        if (FontPath is null)
        {
            missing.Add("a TrueType font with Polish letters (fonts-dejavu-core)");
        }

        if (missing.Count == 0)
        {
            return;
        }

        var message = $"Missing for the OCR tests: {string.Join(", ", missing)}.";
        if (string.Equals(Environment.GetEnvironmentVariable(RequireVariable), "true", StringComparison.OrdinalIgnoreCase))
        {
            Assert.Fail($"{RequireVariable}=true. {message}");
        }

        Assert.Skip(message);
    }

    private static string? FindOnPath(string tool)
    {
        var names = OperatingSystem.IsWindows() ? new[] { tool + ".exe" } : [tool];
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .SelectMany(directory => names.Select(name => Path.Combine(directory, name)))
            .FirstOrDefault(File.Exists);
    }
}
